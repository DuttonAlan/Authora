// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.ApiRoles.Create;

/// <summary>
///     The Service to create an API Role for an API.
/// </summary>
/// <param name="clientRepository">An Instance of a IClientRepository to check the API.</param>
/// <param name="apiRoleRepository">An Instance of a IApiRoleRepository to create the API Role.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the creation.</param>
public sealed class CreateApiRoleService(
    IClientRepository clientRepository,
    IApiRoleRepository apiRoleRepository,
    IAuditLog auditLog,
    ILogger<CreateApiRoleService> logger)
{
    /// <summary>
    ///     Creates an API Role for an API.
    /// </summary>
    /// <param name="clientId">Id of the API (a Client with a Resource Identifier).</param>
    /// <param name="request">The request to create the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The created API Role.</returns>
    /// <exception cref="NotFoundException">Thrown when the Client does not exist.</exception>
    /// <exception cref="ConflictException">Thrown when the Client is no API, or the Name is already used by another API Role of the API.</exception>
    public async Task<ApiRoleResponse> ExecuteAsync(
        Guid clientId,
        CreateApiRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var client = await clientRepository.GetClientById(clientId, cancellationToken)
            ?? throw new NotFoundException($"Client '{clientId}' was not found.");

        // Roles are only released in tokens whose audience is the API, which needs a Resource Identifier.
        if (!client.IsApi)
        {
            throw new ConflictException("Only a Client with a Resource Identifier (an API) can define API Roles.");
        }

        var apiRole = ApiRole.Create(client.Id, request.Name, request.DisplayName, request.Description);

        if (await apiRoleRepository.NameExists(client.Id, apiRole.Name, cancellationToken))
        {
            throw new ConflictException("The Name is already used by another API Role of the API.");
        }

        auditLog.Record(AuditEntry.ForApiRole(
            AuditEventTypes.ApiRoles.Created,
            apiRole.Id,
            $"Name '{apiRole.Name}', API '{client.Name}' ({client.Id})"));

        await apiRoleRepository.CreateApiRole(apiRole, cancellationToken);

        logger.ApiRoleCreated(apiRole.Id, apiRole.Name, client.Id);

        return ApiRoleResponse.From(apiRole);
    }
}
