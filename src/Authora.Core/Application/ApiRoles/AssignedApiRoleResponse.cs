// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.ApiRoles;

/// <summary>
///     Represents an API Role assigned to a Group, together with its API.
/// </summary>
/// <param name="Id" example="0199d1a2-7c3e-7b4a-9f10-5d2e8c1a4b77">Id of the API Role.</param>
/// <param name="Name" example="manager">Name of the API Role as released in the roles claim.</param>
/// <param name="DisplayName" example="Order manager">Human-readable Name of the API Role.</param>
/// <param name="ClientId" example="0199d1a2-7c3e-7b4a-9f10-1a2b3c4d5e6f">Id of the API (the Client) that defines the API Role.</param>
/// <param name="ClientName" example="Orders API">Name of the API.</param>
public sealed record AssignedApiRoleResponse(
    Guid Id,
    string Name,
    string DisplayName,
    Guid ClientId,
    string ClientName)
{
    /// <summary>
    ///     Creates the response for an API Role, which must have its API loaded.
    /// </summary>
    /// <param name="apiRole">The API Role, with its API.</param>
    /// <returns>The response.</returns>
    public static AssignedApiRoleResponse From(ApiRole apiRole)
    {
        ArgumentNullException.ThrowIfNull(apiRole);

        return new AssignedApiRoleResponse(
            apiRole.Id,
            apiRole.Name,
            apiRole.DisplayName,
            apiRole.ClientId,
            apiRole.Client?.Name ?? string.Empty);
    }
}
