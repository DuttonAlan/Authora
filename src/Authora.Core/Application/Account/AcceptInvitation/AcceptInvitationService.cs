// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Users.SetPassword;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Account.AcceptInvitation;

/// <summary>
///     The Service for an invited User to choose their password with the one-time token of the invitation.
/// </summary>
/// <remarks>
///     The link only ever goes to the Email of the User, so using it also verifies the Email. There are no Sessions to
///     end: an invited User never signed in.
/// </remarks>
/// <param name="emailTokenRedeemer">Checks and uses up the token.</param>
/// <param name="userRepository">An Instance of a IUserRepository to save the User.</param>
/// <param name="passwordHasher">The hasher for the password.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="auditLog">The audit log to record the acceptance.</param>
/// <param name="logger">The Logger to record the acceptance.</param>
public sealed class AcceptInvitationService(
    EmailTokenRedeemer emailTokenRedeemer,
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<AcceptInvitationService> logger)
{
    /// <summary>
    ///     Gets the User of a link that still works, without using it up, so the page can show the form only then.
    /// </summary>
    /// <param name="token">The one-time token from the link.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The invited User, or null if the link does not work.</returns>
    public async Task<User?> GetInvitedUserAsync(string? token, CancellationToken cancellationToken = default)
    {
        var user = await emailTokenRedeemer.CheckAsync(token, EmailTokenPurpose.Invitation, cancellationToken);

        return user is { CanSignIn: true } ? user : null;
    }

    /// <summary>
    ///     Uses up the token, sets the password and marks the Email as verified.
    /// </summary>
    /// <param name="request">The token and the password.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the password was set, <see langword="false"/> if the link does not work.</returns>
    /// <exception cref="DomainValidationException">Thrown when the password does not follow the <see cref="PasswordPolicy"/>. The token is not used up then.</exception>
    /// <exception cref="ConflictException">Thrown when the User was changed by another request at the same time. The token is not used up then.</exception>
    public async Task<bool> ExecuteAsync(AcceptInvitationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Checked first, so a refused password does not use up the link.
        PasswordPolicy.ThrowIfInvalid(request.Password, nameof(request));

        // Committed together with the change, so the link keeps working if saving fails.
        await using var transaction = await emailTokenRedeemer.BeginAsync(cancellationToken);

        var user = await emailTokenRedeemer.RedeemAsync(request.Token, EmailTokenPurpose.Invitation, cancellationToken);

        if (user is not { CanSignIn: true })
        {
            // The link of a User who cannot sign in is used up.
            await transaction.CommitAsync(cancellationToken);

            var reason = user is null ? "Unknown, expired, used or replaced link" : "The User cannot sign in";
            var rejected = user is null
                ? new AuditEntry(AuditEventTypes.Account.InvitationAccepted, Details: reason)
                : AuditEntry.ForUser(AuditEventTypes.Account.InvitationAccepted, user.Id, reason);

            logger.InvitationRejected(reason);
            await auditLog.RecordNowAsync(rejected with { Outcome = AuditOutcome.Failed }, cancellationToken);

            return false;
        }

        user.SetPasswordHash(passwordHasher.Hash(request.Password));
        user.MarkEmailVerified(timeProvider.GetUtcNow().UtcDateTime);

        // Strangers may have tried to sign in with the address meanwhile.
        user.Unlock();

        auditLog.Record(AuditEntry.ForUser(AuditEventTypes.Account.InvitationAccepted, user.Id));

        await userRepository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.InvitationAccepted(user.Id);

        return true;
    }
}
