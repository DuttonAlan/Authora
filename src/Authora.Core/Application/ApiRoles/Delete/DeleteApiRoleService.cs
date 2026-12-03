// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.ApiRoles.Delete;

/// <summary>
///     The Service to delete an API Role.
/// </summary>
/// <param name="apiRoleRepository">An Instance of a IApiRoleRepository to delete the API Role.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the deletion.</param>
public sealed class DeleteApiRoleService(
    IApiRoleRepository apiRoleRepository,
    IAuditLog auditLog,
    ILogger<DeleteApiRoleService> logger)
{
    /// <summary>
    ///     Deletes an API Role and its assignments to Users and Groups. Does nothing if the API has no API Role with
    ///     the Id.
    /// </summary>
    /// <param name="clientId">Id of the API.</param>
    /// <param name="apiRoleId">Id of the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the API Role is deleted.</returns>
    public async Task ExecuteAsync(
        Guid clientId,
        Guid apiRoleId,
        CancellationToken cancellationToken = default)
    {
        var apiRole = await apiRoleRepository.GetApiRoleById(apiRoleId, cancellationToken);

        if (apiRole is null || apiRole.ClientId != clientId)
        {
            return;
        }

        auditLog.Record(AuditEntry.ForApiRole(
            AuditEventTypes.ApiRoles.Deleted,
            apiRole.Id,
            $"Name '{apiRole.Name}', API '{apiRole.Client?.Name}' ({apiRole.ClientId})"));

        await apiRoleRepository.DeleteApiRole(apiRole, cancellationToken);

        logger.ApiRoleDeleted(apiRole.Id, apiRole.Name, apiRole.ClientId);
    }
}
