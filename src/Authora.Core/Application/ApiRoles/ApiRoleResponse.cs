// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.ApiRoles;

/// <summary>
///     Represents an API Role of an API.
/// </summary>
/// <param name="Id" example="0199d1a2-7c3e-7b4a-9f10-5d2e8c1a4b77">Id of the API Role.</param>
/// <param name="ClientId" example="0199d1a2-7c3e-7b4a-9f10-1a2b3c4d5e6f">Id of the API (the Client) that defines the API Role.</param>
/// <param name="Name" example="manager">Name of the API Role as released in the roles claim. Unique per API.</param>
/// <param name="DisplayName" example="Order manager">Human-readable Name of the API Role.</param>
/// <param name="Description" example="Can approve and cancel orders.">Description of the API Role, or null if it has none.</param>
/// <param name="CreatedAt">Point in time (UTC) when the API Role was created.</param>
/// <param name="ModifiedAt">Point in time (UTC) when the API Role was last modified, or null if it was never modified.</param>
public sealed record ApiRoleResponse(
    Guid Id,
    Guid ClientId,
    string Name,
    string DisplayName,
    string? Description,
    DateTime CreatedAt,
    DateTime? ModifiedAt)
{
    /// <summary>
    ///     Creates the response for an API Role.
    /// </summary>
    /// <param name="apiRole">The API Role.</param>
    /// <returns>The response.</returns>
    public static ApiRoleResponse From(ApiRole apiRole)
    {
        ArgumentNullException.ThrowIfNull(apiRole);

        return new ApiRoleResponse(
            apiRole.Id,
            apiRole.ClientId,
            apiRole.Name,
            apiRole.DisplayName,
            apiRole.Description,
            apiRole.CreatedAt,
            apiRole.ModifiedAt);
    }
}
