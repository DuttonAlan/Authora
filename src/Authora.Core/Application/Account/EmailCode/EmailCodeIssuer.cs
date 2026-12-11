// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;
using System.Security.Cryptography;

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.Lockout;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Email;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Domain.ValueObjects;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Account.EmailCode;

/// <summary>
///     Sends codes to sign in by email.
/// </summary>
/// <remarks>
///     The caller always gets a token, whether a code was sent or not, and the email is sent in the background, so
///     neither the response nor its time tells whether an account exists.
/// </remarks>
/// <param name="codeRepository">The repository of the codes.</param>
/// <param name="lockout">The lockout of the User.</param>
/// <param name="emailQueue">Sends the email in the background.</param>
/// <param name="emailComposer">Builds the email.</param>
/// <param name="secretGenerator">Generates the token for the browser.</param>
/// <param name="secretHasher">Hashes the token and the code.</param>
/// <param name="timeProvider">The current time.</param>
/// <param name="options">The sign-in settings.</param>
/// <param name="auditLog">The audit log to record the request.</param>
/// <param name="logger">The Logger to record the request.</param>
public sealed class EmailCodeIssuer(
    IEmailSignInCodeRepository codeRepository,
    SignInLockout lockout,
    IEmailQueue emailQueue,
    EmailComposer emailComposer,
    ISecretGenerator secretGenerator,
    ISecretHasher secretHasher,
    TimeProvider timeProvider,
    IOptions<SignInOptions> options,
    IAuditLog auditLog,
    ILogger<EmailCodeIssuer> logger)
{
    /// <summary>
    ///     Sends a code as the first step of a sign-in, if the User can sign in and has a verified Email.
    /// </summary>
    /// <param name="user">The User with the Email, or null if there is none.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The token for the cookie of the browser.</returns>
    public async Task<string> IssueFirstStepAsync(User? user, CancellationToken cancellationToken = default)
    {
        var refusal = user switch
        {
            null => "Unknown Email",
            { CanSignIn: false } => "The User cannot sign in",
            { IsEmailVerified: false } => "The Email is not verified",
            _ => await lockout.IsLockedOutAsync(user, timeProvider.GetUtcNow().UtcDateTime, cancellationToken) ? "The User is locked out" : null
        };

        return await IssueAsync(user, refusal, isAfterPassword: false, cancellationToken);
    }

    /// <summary>
    ///     Sends a code to a User who entered the correct password. The Email does not need to be verified: the password
    ///     is already proven, and the code verifies the Email.
    /// </summary>
    /// <param name="user">The User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The token for the cookie of the browser.</returns>
    public Task<string> IssueAfterPasswordAsync(User user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        return IssueAsync(user, refusal: null, isAfterPassword: true, cancellationToken);
    }

    // Together with the token of the browser: six digits alone could be found by hashing all of them.
    internal static SecretHash HashCode(ISecretHasher secretHasher, string token, string code) => secretHasher.Hash($"{token}:{code}");

    private async Task<string> IssueAsync(User? user, string? refusal, bool isAfterPassword, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var userId = user?.Id ?? Guid.Empty;
        var isKnownBrowser = await lockout.IsKnownDeviceAsync(userId, now, cancellationToken);

        // Counting and saving under one lock, so concurrent requests cannot all see the same allowance. Unknown Emails
        // take a lock of their own, so they run the same queries without waiting for each other.
        await using var transaction = await codeRepository.BeginIssueAsync(user?.Id ?? Guid.NewGuid(), cancellationToken);

        // Also counted for unknown Emails, so both take the same queries.
        var sent = await codeRepository.CountSentSince(userId, isKnownBrowser, now - TimeSpan.FromHours(1), cancellationToken);

        if (sent >= options.Value.MaxEmailCodesPerHour)
        {
            refusal ??= "Too many codes in the last hour";
        }

        var token = secretGenerator.Generate();
        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString($"D{EmailSignInCode.Digits}", CultureInfo.InvariantCulture);
        var lifetime = options.Value.EmailCodeLifetime;

        await codeRepository.CreateCode(
            EmailSignInCode.Create(
                secretHasher.Hash(token),
                HashCode(secretHasher, token, code),
                refusal is null ? user : null,
                isAfterPassword,
                isKnownBrowser,
                now,
                lifetime),
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        // Loaded whether or not a code is sent, so both take the same queries.
        var email = await emailComposer.LoadAsync(EmailType.SignInCode, user?.Locale, cancellationToken);

        if (refusal is null && !emailQueue.TryEnqueue(email.Render(EmailContents.SignInCode(user!, code, lifetime))))
        {
            refusal = "The email queue is full";
        }

        // The address is not recorded: whoever typed it may not have an account.
        var entry = user is null
            ? new AuditEntry(AuditEventTypes.Account.SignInCodeRequested, Details: refusal)
            : AuditEntry.ForUser(
                AuditEventTypes.Account.SignInCodeRequested,
                user.Id,
                refusal ?? (isAfterPassword ? "After the password" : "First step"));

        await auditLog.RecordNowAsync(
            refusal is null ? entry : entry with { Outcome = AuditOutcome.Failed },
            cancellationToken);

        if (refusal is null)
        {
            logger.SignInCodeSent(userId);
        }
        else
        {
            logger.SignInCodeNotSent(user?.Id, refusal);
        }

        return token;
    }
}
