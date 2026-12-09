// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.SignInPolicies;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.Users.SendInvitation;

/// <summary>
///     The Service for an administrator to send the invitation of a User again, e.g. after it expired.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to load the User.</param>
/// <param name="invitationSender">Prepares and sends the invitation.</param>
/// <param name="privilegeGuard">The guard that checks that the caller holds all Permissions of the User.</param>
/// <param name="signInMethodChecker">Checks whether the User has a way to sign in.</param>
public sealed class SendInvitationService(
    IUserRepository userRepository,
    InvitationSender invitationSender,
    SignInMethodChecker signInMethodChecker,
    PrivilegeGuard privilegeGuard)
{
    /// <summary>
    ///     Sends a new invitation. Earlier ones stop working.
    /// </summary>
    /// <param name="id">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the mail server accepted the email.</returns>
    /// <exception cref="NotFoundException">Thrown when the User does not exist.</exception>
    /// <exception cref="ConflictException">Thrown when email delivery is not configured, the User is deleted or deactivated, or no invitation is open.</exception>
    /// <exception cref="ForbiddenException">Thrown when the caller may not act on the User.</exception>
    /// <exception cref="EmailDeliveryException">Thrown when the mail server could not be reached or rejected the email.</exception>
    public async Task ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!invitationSender.IsAvailable)
        {
            throw new ConflictException($"Email delivery is not configured ('{EmailOptions.SectionName}:{nameof(EmailOptions.Host)}'), so no invitation can be sent.");
        }

        User user;
        EmailMessage message;

        await using (var transaction = await privilegeGuard.BeginChangeAsync(cancellationToken))
        {
            user = await userRepository.GetUserById(id, cancellationToken)
                ?? throw new NotFoundException($"User '{id}' was not found.");

            DeletedUserGuard.EnsureNotDeleted(user);

            if (!user.CanSignIn)
            {
                throw new ConflictException("The User is deactivated. Activate the User first.");
            }

            // Also for a User whose only way to sign in is gone, e.g. after they lost their passkey.
            if (!user.IsInvitationPending && await signInMethodChecker.CanSignInAsync(user.Id, cancellationToken: cancellationToken))
            {
                throw new ConflictException("The User already has a way to sign in. Send a password reset link instead, or remove the passkey they lost first.");
            }

            await privilegeGuard.EnsureCanActOnUserAsync(
                user.Id,
                AuditEntry.ForUser(AuditEventTypes.Users.InvitationSent, user.Id),
                cancellationToken);

            // Joins the transaction, so the token is only saved if the check passed.
            message = await invitationSender.PrepareAsync(user, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        await invitationSender.SendAsync(user, message, cancellationToken);
    }
}
