// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.Registration;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Users.Approve;

/// <summary>
///     The Service to approve a self-registered User who waits for approval, so they can sign in.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to approve the User.</param>
/// <param name="privilegeGuard">The guard that checks that the caller holds all Permissions of the User.</param>
/// <param name="emailSender">Tells whether the User can be told by email.</param>
/// <param name="emailQueue">Sends the email that tells the User, after the approval is saved.</param>
/// <param name="emailComposer">Builds the email.</param>
/// <param name="oauthOptions">The Issuer the link to sign in is built from.</param>
/// <param name="auditLog">The audit log to record the approval.</param>
/// <param name="logger">The Logger to record the approval.</param>
public sealed class ApproveUserService(
    IUserRepository userRepository,
    PrivilegeGuard privilegeGuard,
    IEmailSender emailSender,
    IEmailQueue emailQueue,
    EmailComposer emailComposer,
    IOptions<OAuthOptions> oauthOptions,
    IAuditLog auditLog,
    ILogger<ApproveUserService> logger)
{
    /// <summary>
    ///     Approves the User and tells them by email, if email delivery is configured. A failed email does not undo the
    ///     approval.
    /// </summary>
    /// <param name="id">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the User is approved.</returns>
    /// <exception cref="NotFoundException">Thrown when the User does not exist.</exception>
    /// <exception cref="ConflictException">Thrown when the User does not wait for approval.</exception>
    /// <exception cref="ForbiddenException">Thrown when the caller may not act on the User.</exception>
    public async Task ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await privilegeGuard.BeginChangeAsync(cancellationToken);

        var user = await userRepository.GetUserById(id, cancellationToken)
            ?? throw new NotFoundException($"User '{id}' was not found.");

        if (user.State != UserState.PendingApproval)
        {
            throw new ConflictException("The User does not wait for approval.");
        }

        var entry = AuditEntry.ForUser(AuditEventTypes.Users.Approved, user.Id);

        await privilegeGuard.EnsureCanActOnUserAsync(user.Id, entry, cancellationToken);

        user.Approve();
        auditLog.Record(entry);

        await userRepository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.UserApproved(user.Id);

        if (!emailSender.IsEnabled)
        {
            return;
        }

        var issuer = oauthOptions.Value.Issuer;
        var message = await emailComposer.ComposeAsync(EmailContents.AccountApproved(user, new Uri(issuer + RegistrationLink.SignInPath, UriKind.Absolute)), cancellationToken);

        // Sent in the background; delivery failures are logged by the queue.
        if (!emailQueue.TryEnqueue(message))
        {
            logger.ApprovalEmailNotQueued(user.Id);
        }
    }
}
