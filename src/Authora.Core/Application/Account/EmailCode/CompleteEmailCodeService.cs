// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.Lockout;
using Authora.Core.Application.Account.PendingSignIn;
using Authora.Core.Application.Account.SignIn;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Telemetry;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Account.EmailCode;

/// <summary>
///     The Service to sign in with a code sent by email.
/// </summary>
/// <remarks>
///     Every failure looks the same for Users who exist and those who do not, also a lockout: a code is wrong until its
///     attempts are used up, and then no longer works.
/// </remarks>
/// <param name="codeRepository">The repository of the codes.</param>
/// <param name="policyRepository">The repository of the sign-in policy.</param>
/// <param name="userRepository">The repository of the Users.</param>
/// <param name="lockout">The lockout of the User.</param>
/// <param name="completer">Starts the Session, or asks for the second factor.</param>
/// <param name="secretHasher">Hashes the token and the code.</param>
/// <param name="timeProvider">The current time.</param>
/// <param name="auditLog">The audit log to record failures.</param>
/// <param name="metrics">Counts the sign-ins.</param>
/// <param name="logger">The Logger to record failures.</param>
public sealed class CompleteEmailCodeService(
    IEmailSignInCodeRepository codeRepository,
    ISignInPolicyRepository policyRepository,
    IUserRepository userRepository,
    SignInLockout lockout,
    FirstStepCompleter completer,
    ISecretHasher secretHasher,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    AuthoraMetrics metrics,
    ILogger<CompleteEmailCodeService> logger)
{
    /// <summary>
    ///     Gets the open code of a browser.
    /// </summary>
    /// <param name="token">The token in the cookie.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>What the page shows, or null if there is no open code.</returns>
    public async Task<OpenEmailCodeResponse?> GetAsync(string? token, CancellationToken cancellationToken = default)
    {
        return await FindAsync(token, cancellationToken) is { } stored ? new OpenEmailCodeResponse(stored.IsAfterPassword) : null;
    }

    /// <summary>
    ///     Checks a code and signs the User in.
    /// </summary>
    /// <param name="token">The token in the cookie.</param>
    /// <param name="code">The code as entered. Spaces are ignored.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The result.</returns>
    public async Task<EmailCodeResult> ExecuteAsync(string? token, string code, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(code);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        // Counted before the code is compared, so concurrent requests cannot try more often.
        if (await FindAsync(token, cancellationToken) is not { } stored
            || !await codeRepository.TryCountAttempt(stored.Id, now, cancellationToken))
        {
            return EmailCodeResult.Expired;
        }

        var user = stored.UserId is { } userId ? await userRepository.GetUserById(userId, cancellationToken) : null;

        if (user is null)
        {
            metrics.SignIn(AuthoraMetrics.SignInResults.Failed, Method(stored));

            return EmailCodeResult.WrongCode;
        }

        if (!user.CanSignIn || !stored.IsFor(user))
        {
            return await FailAsync(stored, user, "The User cannot sign in or was changed since the code was sent", AuthoraMetrics.SignInResults.Failed, cancellationToken);
        }

        if (await lockout.IsLockedOutAsync(user, now, cancellationToken))
        {
            return await FailAsync(stored, user, "The User is locked out", AuthoraMetrics.SignInResults.LockedOut, cancellationToken);
        }

        var digits = string.Concat(code.Where(character => !char.IsWhiteSpace(character)));

        if (EmailCodeIssuer.HashCode(secretHasher, token!, digits) != stored.CodeHash)
        {
            var lockoutEndAt = await lockout.RecordFailureAsync(user.Id, now, cancellationToken);
            var failed = await FailAsync(stored, user, "Wrong code sent by email", AuthoraMetrics.SignInResults.Failed, cancellationToken);
            await lockout.ReportLockoutAsync(user.Id, lockoutEndAt, now, cancellationToken);

            return failed;
        }

        // Turned off since the code was sent.
        var policy = await policyRepository.GetCurrent(cancellationToken);

        if (!(stored.IsAfterPassword ? policy.PasswordEnabled : policy.EmailCodeEnabled))
        {
            return await FailAsync(stored, user, "This way to sign in was turned off", AuthoraMetrics.SignInResults.Failed, cancellationToken);
        }

        if (!await codeRepository.TryConsume(stored.Id, now, cancellationToken))
        {
            return EmailCodeResult.Expired;
        }

        // The code reached the mailbox.
        user.MarkEmailVerified(now);

        try
        {
            var signIn = await completer.CompleteAsync(
                user,
                stored.IsAfterPassword
                    ? [AuthenticationMethods.Password, AuthenticationMethods.EmailCode]
                    : [AuthenticationMethods.EmailCode],
                "code by email",
                cancellationToken);

            metrics.SignIn(
                signIn.IsPending ? AuthoraMetrics.SignInResults.PendingSecondFactor : AuthoraMetrics.SignInResults.Succeeded,
                Method(stored));

            return new EmailCodeResult(EmailCodeStatus.Completed, signIn);
        }
        catch (ConflictException)
        {
            // The User was changed at the same time, e.g. by a password reset. The code is used up.
            logger.SignInFailed(user.Id, "the User was changed by another request at the same time");

            return EmailCodeResult.Expired;
        }
    }

    private static string Method(EmailSignInCode code)
        => code.IsAfterPassword ? AuthoraMetrics.SignInMethods.Password : AuthoraMetrics.SignInMethods.EmailCode;

    private async Task<EmailSignInCode?> FindAsync(string? token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(token) || token.Length > PendingSignInReader.MaxTokenLength)
        {
            return null;
        }

        var stored = await codeRepository.FindByTokenHash(secretHasher.Hash(token), cancellationToken);

        return stored?.IsOpen(timeProvider.GetUtcNow().UtcDateTime) == true ? stored : null;
    }

    private async Task<EmailCodeResult> FailAsync(
        EmailSignInCode stored,
        User user,
        string reason,
        string outcome,
        CancellationToken cancellationToken)
    {
        metrics.SignIn(outcome, Method(stored));
        logger.SignInFailed(user.Id, reason);

        var entry = AuditEntry.ForUser(AuditEventTypes.Account.SignIn, user.Id, reason);
        await auditLog.RecordNowAsync(entry with { Outcome = AuditOutcome.Failed }, cancellationToken);

        return EmailCodeResult.WrongCode;
    }
}

/// <summary>
///     Represents a code a browser waits for.
/// </summary>
/// <param name="IsAfterPassword">Whether the User entered the correct password before.</param>
public sealed record OpenEmailCodeResponse(bool IsAfterPassword);

/// <summary>
///     The outcome of entering a code sent by email.
/// </summary>
public enum EmailCodeStatus
{
    /// <summary>The code was correct.</summary>
    Completed,

    /// <summary>The code was wrong, or the User cannot sign in.</summary>
    WrongCode,

    /// <summary>The code expired, was used or was tried too often.</summary>
    Expired
}

/// <summary>
///     Represents the result of entering a code sent by email.
/// </summary>
/// <param name="Status">The outcome.</param>
/// <param name="SignIn">The sign-in, if the code was correct.</param>
public sealed record EmailCodeResult(EmailCodeStatus Status, SignInResult? SignIn = null)
{
    /// <summary>The code was wrong.</summary>
    public static readonly EmailCodeResult WrongCode = new(EmailCodeStatus.WrongCode);

    /// <summary>The code no longer works.</summary>
    public static readonly EmailCodeResult Expired = new(EmailCodeStatus.Expired);
}
