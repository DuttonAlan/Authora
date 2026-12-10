// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.Sessions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Users.Deactivate;

/// <summary>
///     The Service to deactivate a User.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to deactivate a User.</param>
/// <param name="sessionRevoker">Revokes the Sessions of the User and their Grants and notifies their Clients.</param>
/// <param name="privilegeGuard">The guard that checks that the caller holds all Permissions of the User.</param>
/// <param name="timeProvider">The TimeProvider for the revocation time.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the deactivation.</param>
public sealed class DeactivateUserService(
    IUserRepository userRepository,
    SessionRevoker sessionRevoker,
    PrivilegeGuard privilegeGuard,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<DeactivateUserService> logger)
{
    /// <summary>
    ///     Deactivates a User, so the User can no longer sign in.
    /// </summary>
    /// <remarks>
    ///     The Security Stamp is rotated, so all Sessions and Refresh Tokens of the User become invalid. The Sessions
    ///     and their Grants are revoked, and their Clients notified (back-channel logout).
    ///     Does nothing if the User is already deactivated.
    /// </remarks>
    /// <param name="id">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the User is deactivated.</returns>
    /// <exception cref="NotFoundException">Thrown when the User does not exist.</exception>
    /// <exception cref="ConflictException">Thrown when the User is deleted, waits for approval or is the last administrator.</exception>
    /// <exception cref="ForbiddenException">Thrown when the caller may not act on the User.</exception>
    public async Task ExecuteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await privilegeGuard.BeginChangeAsync(cancellationToken);

        var user = await userRepository.GetUserById(id, cancellationToken)
            ?? throw new NotFoundException($"User '{id}' was not found.");

        if (user.State == UserState.Deleted)
        {
            throw new ConflictException("A deleted User cannot be deactivated.");
        }

        // Deactivating and then activating would let the User in without an approval.
        if (user.State == UserState.PendingApproval)
        {
            throw new ConflictException("The User waits for approval. Approve the User, or delete them to reject the registration.");
        }

        var entry = AuditEntry.ForUser(AuditEventTypes.Users.Deactivated, user.Id);

        await privilegeGuard.EnsureCanActOnUserAsync(user.Id, entry, cancellationToken);

        if (user.State == UserState.Deactivated)
        {
            return;
        }

        await AdministratorGuard.EnsureNotLastAdministratorAsync(userRepository, user, cancellationToken);

        user.Deactivate();

        await sessionRevoker.RevokeSessionsOfUserAsync(user.Id, exceptSessionId: null, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);

        auditLog.Record(entry);

        await userRepository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.UserDeactivated(user.Id);
    }
}
