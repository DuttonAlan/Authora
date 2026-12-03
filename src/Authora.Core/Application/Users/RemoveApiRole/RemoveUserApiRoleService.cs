// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.ApiRoles;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Users.RemoveApiRole;

/// <summary>
///     The Service to remove an API Role from a User.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to change the User.</param>
/// <param name="privilegeGuard">The guard that checks that the caller holds all Permissions of the User.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the removal.</param>
public sealed class RemoveUserApiRoleService(
    IUserRepository userRepository,
    PrivilegeGuard privilegeGuard,
    IAuditLog auditLog,
    ILogger<RemoveUserApiRoleService> logger)
{
    /// <summary>
    ///     Removes an API Role assigned directly to a User. Does nothing if it is not assigned directly; an API Role
    ///     the User has through a Group stays.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="apiRoleId">Id of the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the API Role is removed.</returns>
    /// <exception cref="NotFoundException">Thrown when the User does not exist.</exception>
    /// <exception cref="ConflictException">Thrown when the User is deleted.</exception>
    /// <exception cref="ForbiddenException">Thrown when the caller may not act on the User.</exception>
    public async Task ExecuteAsync(
        Guid userId,
        Guid apiRoleId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await privilegeGuard.BeginChangeAsync(cancellationToken);

        var user = await userRepository.GetUserWithApiRolesById(userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        DeletedUserGuard.EnsureNotDeleted(user);

        var apiRole = user.ApiRoles.FirstOrDefault(apiRole => apiRole.Id == apiRoleId);

        if (apiRole is null)
        {
            return;
        }

        var entry = AuditEntry.ForUser(
            AuditEventTypes.Users.ApiRoleRemoved,
            user.Id,
            $"API Role '{apiRole.Name}' ({apiRole.Id}) of API '{apiRole.Client?.Name}' ({apiRole.ClientId})");

        await privilegeGuard.EnsureCanActOnUserAsync(user.Id, entry, cancellationToken);

        user.RemoveApiRole(apiRole.Id);
        auditLog.Record(entry);

        await userRepository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.UserApiRoleRemoved(user.Id, apiRole.Id, apiRole.Name, apiRole.ClientId);
    }
}
