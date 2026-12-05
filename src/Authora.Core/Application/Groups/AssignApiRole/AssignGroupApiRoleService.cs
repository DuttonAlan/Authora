// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.ApiRoles;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Groups.AssignApiRole;

/// <summary>
///     The Service to assign an API Role to a Group.
/// </summary>
/// <param name="groupRepository">An Instance of a IGroupRepository to change the Group.</param>
/// <param name="apiRoleRepository">An Instance of a IApiRoleRepository to get the API Role.</param>
/// <param name="privilegeGuard">The guard that keeps callers from giving their own Groups API Roles.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the assignment.</param>
public sealed class AssignGroupApiRoleService(
    IGroupRepository groupRepository,
    IApiRoleRepository apiRoleRepository,
    PrivilegeGuard privilegeGuard,
    IAuditLog auditLog,
    ILogger<AssignGroupApiRoleService> logger)
{
    /// <summary>
    ///     Assigns an API Role to a Group, so every member has it. Does nothing if it is already assigned.
    /// </summary>
    /// <remarks>
    ///     API Roles hold no Authora Permissions, so unlike <see cref="AssignRole.AssignGroupRoleService"/> there is
    ///     nothing the caller must hold. A caller who is not an administrator cannot assign them to a Group they are a
    ///     member of, see <see cref="PrivilegeGuard.EnsureCanAssignApiRoleToGroupAsync"/>.
    /// </remarks>
    /// <param name="groupId">Id of the Group.</param>
    /// <param name="apiRoleId">Id of the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the API Role is assigned.</returns>
    /// <exception cref="NotFoundException">Thrown when the Group or the API Role does not exist.</exception>
    /// <exception cref="ForbiddenException">Thrown when the caller is a member of the Group and no administrator.</exception>
    public async Task ExecuteAsync(
        Guid groupId,
        Guid apiRoleId,
        CancellationToken cancellationToken = default)
    {
        // Holds the privilege lock, so the caller cannot join the Group between the check and the change.
        await using var transaction = await privilegeGuard.BeginChangeAsync(cancellationToken);

        var group = await groupRepository.GetGroupById(groupId, cancellationToken)
            ?? throw new NotFoundException($"Group '{groupId}' was not found.");

        if (group.ApiRoles.Any(apiRole => apiRole.Id == apiRoleId))
        {
            return;
        }

        var apiRole = await apiRoleRepository.GetApiRoleById(apiRoleId, cancellationToken)
            ?? throw new NotFoundException($"API Role '{apiRoleId}' was not found.");

        var entry = AuditEntry.ForGroup(
            AuditEventTypes.Groups.ApiRoleAssigned,
            group.Id,
            $"API Role '{apiRole.Name}' ({apiRole.Id}) of API '{apiRole.Client?.Name}' ({apiRole.ClientId})");

        await privilegeGuard.EnsureCanAssignApiRoleToGroupAsync(group.Id, entry, cancellationToken);

        group.AssignApiRole(apiRole);
        auditLog.Record(entry);

        // A concurrent assignment of the same API Role fails with a ConflictException (unique violation).
        await groupRepository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.GroupApiRoleAssigned(group.Id, group.Name, apiRole.Id, apiRole.Name, apiRole.ClientId);
    }
}
