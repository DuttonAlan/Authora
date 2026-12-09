// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account;
using Authora.Core.Application.Account.Sessions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.SignInPolicies;
using Authora.Core.Application.Mfa;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Users.RecoverAdministrator;

/// <summary>
///     The Service behind the command <c>recover-admin</c>: lets an administrator back in who lost their second factor
///     or password when no other administrator can help.
/// </summary>
/// <remarks>
///     It checks no Permission, because whoever runs commands on the server controls Authora anyway. Never call it from
///     a request.
/// </remarks>
/// <param name="userRepository">An Instance of a IUserRepository to load and save the administrator.</param>
/// <param name="mfaRepository">An Instance of a IMfaRepository to remove the authenticator app and the recovery codes.</param>
/// <param name="passkeyRepository">An Instance of a IPasskeyRepository to remove the passkeys.</param>
/// <param name="deviceRepository">An Instance of a IKnownDeviceRepository to end lockouts in known browsers.</param>
/// <param name="sessionRevoker">Ends the Sessions and revokes their Grants.</param>
/// <param name="emailTokenIssuer">The issuer of the one-time token in the link.</param>
/// <param name="timeProvider">The TimeProvider for the revocation and the expiry of the link.</param>
/// <param name="passwordResetOptions">The settings with the lifetime of the link.</param>
/// <param name="oauthOptions">The settings with the Issuer, the base of the link.</param>
/// <param name="auditLog">The audit log to record the recovery.</param>
/// <param name="logger">The Logger to record the recovery.</param>
/// <param name="policyRepository">The repository of the sign-in policy.</param>
public sealed class RecoverAdministratorService(
    IUserRepository userRepository,
    IMfaRepository mfaRepository,
    IPasskeyRepository passkeyRepository,
    IKnownDeviceRepository deviceRepository,
    SessionRevoker sessionRevoker,
    EmailTokenIssuer emailTokenIssuer,
    ISignInPolicyRepository policyRepository,
    TimeProvider timeProvider,
    IOptions<PasswordResetOptions> passwordResetOptions,
    IOptions<OAuthOptions> oauthOptions,
    IAuditLog auditLog,
    ILogger<RecoverAdministratorService> logger)
{
    /// <summary>
    ///     Removes the second factors of an administrator, ends their lockouts, Sessions and tokens, and issues a link to
    ///     set a new password.
    /// </summary>
    /// <param name="email">The Email of the administrator.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the command.</param>
    /// <returns>The link and when it expires.</returns>
    /// <exception cref="NotFoundException">Thrown when no User has the Email.</exception>
    /// <exception cref="ConflictException">Thrown when the User is no administrator or is deactivated.</exception>
    public async Task<RecoverAdministratorResponse> ExecuteAsync(string email, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        // The lock of every change of rights, so the User cannot lose the administrator Role meanwhile.
        await using var transaction = await userRepository.BeginPrivilegeChangeAsync(cancellationToken);

        var found = await userRepository.GetUserByNormalizedEmail(User.Normalize(email), cancellationToken);
        var user = found is null ? null : await userRepository.GetUserById(found.Id, cancellationToken);

        if (user is null || user.State == UserState.Deleted)
        {
            throw new NotFoundException("No User has this Email.");
        }

        if (!user.Roles.Any(role => role.IsAdministrator))
        {
            throw new ConflictException("The User is not an administrator. An administrator can help them in the admin interface.");
        }

        if (!user.CanSignIn)
        {
            throw new ConflictException("The administrator is deactivated. Another administrator must activate them first.");
        }

        await using var mfaTransaction = await mfaRepository.BeginMfaChangeAsync(user.Id, cancellationToken);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var removed = await SecondFactorRemover.RemoveAllAsync(mfaRepository, passkeyRepository, user.Id, cancellationToken);

        user.Unlock();
        user.RotateSecurityStamp();

        await deviceRepository.Unlock(user.Id, cancellationToken);
        await sessionRevoker.RevokeSessionsOfUserAsync(user.Id, exceptSessionId: null, now, cancellationToken);

        auditLog.Record(AuditEntry.ForUser(AuditEventTypes.System.AdministratorRecovered, user.Id, removed ?? "No second factor to remove"));

        // The link sets a password, so it must be enough to sign in, also if emails do not arrive.
        var policy = await policyRepository.GetForUpdate(cancellationToken);
        var policyChanged = !policy.PasswordEnabled || policy.EmailCodeAfterPassword;

        if (policyChanged)
        {
            policy.Update(
                passwordEnabled: true,
                policy.EmailCodeEnabled,
                policy.PasskeyEnabled,
                policy.RequireMfa,
                emailCodeAfterPassword: false);
            auditLog.Record(AuditEntry.ForSignInPolicy(AuditEventTypes.SignInPolicy.Updated, $"By recover-admin. {policy.Describe()}"));
            logger.SignInPolicyRecovered(policy.Describe());
        }

        await userRepository.SaveChangesAsync(cancellationToken);

        // After the new security stamp, which the token is bound to.
        var lifetime = passwordResetOptions.Value.LinkLifetime;
        var token = await emailTokenIssuer.IssueAsync(user, EmailTokenPurpose.PasswordReset, lifetime, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        logger.AdministratorRecovered(user.Id);

        return new RecoverAdministratorResponse(PasswordResetLink.Create(oauthOptions.Value.Issuer, token), now + lifetime, policyChanged);
    }
}

/// <summary>
///     The link with which a recovered administrator sets a new password.
/// </summary>
/// <param name="Link">The link. It works once.</param>
/// <param name="ExpiresAt">When the link expires (UTC).</param>
/// <param name="SignInPolicyChanged">Whether password sign-in was turned on, or the code by email after it off, for everyone.</param>
public sealed record RecoverAdministratorResponse(Uri Link, DateTime ExpiresAt, bool SignInPolicyChanged = false)
{
    /// <summary>
    ///     Leaves out the link, so it cannot end up in a log.
    /// </summary>
    /// <returns>The expiry only.</returns>
    public override string ToString() => $"RecoverAdministratorResponse(ExpiresAt = {ExpiresAt:O})";
}
