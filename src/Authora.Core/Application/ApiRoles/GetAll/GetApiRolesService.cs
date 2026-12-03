// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Exceptions;

namespace Authora.Core.Application.ApiRoles.GetAll;

/// <summary>
///     The Service to get the API Roles of an API.
/// </summary>
/// <param name="clientRepository">An Instance of a IClientRepository to check the Client.</param>
/// <param name="apiRoleRepository">An Instance of a IApiRoleRepository to get the API Roles.</param>
public sealed class GetApiRolesService(
    IClientRepository clientRepository,
    IApiRoleRepository apiRoleRepository)
{
    /// <summary>
    ///     Gets the API Roles of an API, ordered by their Name.
    /// </summary>
    /// <param name="clientId">Id of the API.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The API Roles, or an empty list if the Client has none.</returns>
    /// <exception cref="NotFoundException">Thrown when the Client does not exist.</exception>
    public async Task<IReadOnlyList<ApiRoleResponse>> ExecuteAsync(
        Guid clientId,
        CancellationToken cancellationToken = default)
    {
        _ = await clientRepository.GetClientById(clientId, cancellationToken)
            ?? throw new NotFoundException($"Client '{clientId}' was not found.");

        var apiRoles = await apiRoleRepository.GetApiRolesOfClient(clientId, cancellationToken);

        return apiRoles.Select(ApiRoleResponse.From).ToList();
    }
}
