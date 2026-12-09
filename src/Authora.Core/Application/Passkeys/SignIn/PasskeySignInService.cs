// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account;
using Authora.Core.Application.Account.SignIn;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain;
using Authora.Core.Domain.Enums;
using Authora.Core.Telemetry;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Passkeys.SignIn;

/// <summary>
///     The Service to sign in with a passkey alone. The authenticator must verify the User with a PIN, fingerprint or
///     face, so the passkey counts as both steps.
/// </summary>
/// <remarks>
///     A lockout does not apply: it protects secrets that can be guessed, and must not let strangers keep the User out.
/// </remarks>
/// <param name="policyRepository">The repository of the sign-in policy.</param>
/// <param name="userRepository">The repository of the Users.</param>
/// <param name="verifier">Checks the response of the browser.</param>
/// <param name="completer">Starts the Session.</param>
/// <param name="auditLog">The audit log to record failures.</param>
/// <param name="metrics">Counts the sign-ins.</param>
/// <param name="logger">The Logger to record failures.</param>
public sealed class PasskeySignInService(
    ISignInPolicyRepository policyRepository,
    IUserRepository userRepository,
    PasskeyVerifier verifier,
    FirstStepCompleter completer,
    IAuditLog auditLog,
    AuthoraMetrics metrics,
    ILogger<PasskeySignInService> logger)
{
    /// <summary>
    ///     Checks the response of the browser and signs the User in.
    /// </summary>
    /// <param name="responseJson">The response of <c>navigator.credentials.get()</c> as JSON.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The sign-in.</returns>
    public async Task<SignInResult> ExecuteAsync(string? responseJson, CancellationToken cancellationToken = default)
    {
        var result = (await policyRepository.GetCurrent(cancellationToken)).PasskeyEnabled
            ? await SignInAsync(responseJson, cancellationToken)
            : SignInResult.Failed;

        metrics.SignIn(
            result.Succeeded ? AuthoraMetrics.SignInResults.Succeeded : AuthoraMetrics.SignInResults.Failed,
            AuthoraMetrics.SignInMethods.Passkey);

        return result;
    }

    private async Task<SignInResult> SignInAsync(string? responseJson, CancellationToken cancellationToken)
    {
        if (await verifier.VerifySignInAsync(responseJson, cancellationToken) is not { } passkey)
        {
            return SignInResult.Failed;
        }

        var user = await userRepository.GetUserById(passkey.UserId, cancellationToken);

        if (user is not { CanSignIn: true })
        {
            logger.SignInFailed(passkey.UserId, "the User cannot sign in");

            var entry = AuditEntry.ForUser(AuditEventTypes.Account.SignIn, passkey.UserId, "The User cannot sign in");
            await auditLog.RecordNowAsync(entry with { Outcome = AuditOutcome.Failed }, cancellationToken);

            return SignInResult.Failed;
        }

        try
        {
            return await completer.CompleteAsync(
                user,
                [passkey.AuthenticationMethod, AuthenticationMethods.MultiFactor],
                $"passkey {passkey.Id}",
                cancellationToken);
        }
        catch (ConflictException)
        {
            logger.SignInFailed(user.Id, "the User was changed by another request at the same time");

            return SignInResult.Failed;
        }
    }
}
