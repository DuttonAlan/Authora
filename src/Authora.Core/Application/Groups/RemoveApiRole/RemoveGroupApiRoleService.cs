// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.ApiRoles;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Groups.RemoveApiRole;

/// <summary>
///     The Service to remove an API Role from a Group.
/// </summary>
/// <param name="groupRepository">An Instance of a IGroupRepository to change the Group.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the removal.</param>
public sealed class RemoveGroupApiRoleService(
    IGroupRepository groupRepository,
    IAuditLog auditLog,
    ILogger<RemoveGroupApiRoleService> logger)
{
    /// <summary>
    ///     Removes an API Role from a Group. Does nothing if it is not assigned.
    /// </summary>
    /// <param name="groupId">Id of the Group.</param>
    /// <param name="apiRoleId">Id of the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the API Role is removed.</returns>
    /// <exception cref="NotFoundException">Thrown when the Group does not exist.</exception>
    public async Task ExecuteAsync(
        Guid groupId,
        Guid apiRoleId,
        CancellationToken cancellationToken = default)
    {
        var group = await groupRepository.GetGroupById(groupId, cancellationToken)
            ?? throw new NotFoundException($"Group '{groupId}' was not found.");

        var apiRole = group.ApiRoles.FirstOrDefault(apiRole => apiRole.Id == apiRoleId);

        if (apiRole is null)
        {
            return;
        }

        group.RemoveApiRole(apiRole.Id);
        auditLog.Record(AuditEntry.ForGroup(
            AuditEventTypes.Groups.ApiRoleRemoved,
            group.Id,
            $"API Role '{apiRole.Name}' ({apiRole.Id}) of API '{apiRole.Client?.Name}' ({apiRole.ClientId})"));

        await groupRepository.SaveChangesAsync(cancellationToken);

        logger.GroupApiRoleRemoved(group.Id, group.Name, apiRole.Id, apiRole.Name, apiRole.ClientId);
    }
}
