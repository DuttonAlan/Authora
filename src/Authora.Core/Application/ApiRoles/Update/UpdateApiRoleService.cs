// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.ApiRoles.Update;

/// <summary>
///     The Service to update an API Role.
/// </summary>
/// <param name="apiRoleRepository">An Instance of a IApiRoleRepository to change the API Role.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the update.</param>
public sealed class UpdateApiRoleService(
    IApiRoleRepository apiRoleRepository,
    IAuditLog auditLog,
    ILogger<UpdateApiRoleService> logger)
{
    /// <summary>
    ///     Updates the Display Name and the Description of an API Role.
    /// </summary>
    /// <param name="clientId">Id of the API.</param>
    /// <param name="apiRoleId">Id of the API Role.</param>
    /// <param name="request">The request to update the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the API Role is updated.</returns>
    /// <exception cref="NotFoundException">Thrown when the API has no API Role with the Id.</exception>
    public async Task ExecuteAsync(
        Guid clientId,
        Guid apiRoleId,
        UpdateApiRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var apiRole = await apiRoleRepository.GetApiRoleById(apiRoleId, cancellationToken);

        if (apiRole is null || apiRole.ClientId != clientId)
        {
            throw new NotFoundException($"API Role '{apiRoleId}' of Client '{clientId}' was not found.");
        }

        if (request.DisplayName is not null)
        {
            apiRole.SetDisplayName(request.DisplayName);
        }

        if (request.Description is not null)
        {
            apiRole.SetDescription(request.Description);
        }

        auditLog.Record(AuditEntry.ForApiRole(
            AuditEventTypes.ApiRoles.Updated,
            apiRole.Id,
            $"Name '{apiRole.Name}', API '{apiRole.Client?.Name}' ({apiRole.ClientId})"));

        // Only changed values are written; ModifiedAt is set when saving.
        await apiRoleRepository.SaveChangesAsync(cancellationToken);

        logger.ApiRoleUpdated(apiRole.Id, apiRole.Name, apiRole.ClientId);
    }
}
