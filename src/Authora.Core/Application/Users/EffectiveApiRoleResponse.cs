// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Users;

/// <summary>
///     Represents an API Role a User has, directly or through Groups, together with its API.
/// </summary>
/// <param name="Id" example="0199d1a2-7c3e-7b4a-9f10-5d2e8c1a4b77">Id of the API Role.</param>
/// <param name="Name" example="manager">Name of the API Role as released in the roles claim.</param>
/// <param name="DisplayName" example="Order manager">Human-readable Name of the API Role.</param>
/// <param name="ClientId" example="0199d1a2-7c3e-7b4a-9f10-1a2b3c4d5e6f">Id of the API (the Client) that defines the API Role.</param>
/// <param name="ClientName" example="Orders API">Name of the API.</param>
/// <param name="IsDirect">Whether the API Role is assigned to the User directly.</param>
/// <param name="Groups">The Groups of the User that have the API Role, ordered by their Name.</param>
public sealed record EffectiveApiRoleResponse(
    Guid Id,
    string Name,
    string DisplayName,
    Guid ClientId,
    string ClientName,
    bool IsDirect,
    IReadOnlyList<UserGroupResponse> Groups);
