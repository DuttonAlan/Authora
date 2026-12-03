// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Exceptions;

namespace Authora.Core.Application.Users.GetApiRoles;

/// <summary>
///     The Service to get the effective API Roles of a User.
/// </summary>
/// <param name="userRepository">An Instance of a IUserRepository to get the User.</param>
public sealed class GetUserApiRolesService(IUserRepository userRepository)
{
    /// <summary>
    ///     Gets the effective API Roles of a User, ordered by their API and Name: the API Roles assigned directly and
    ///     those of the Groups of the User, together with where each comes from.
    /// </summary>
    /// <remarks>
    ///     Lists the assignments as stored. A deactivated User keeps them, but no token carries them while the User
    ///     cannot sign in.
    /// </remarks>
    /// <param name="id">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The API Roles of the User.</returns>
    /// <exception cref="NotFoundException">Thrown when the User does not exist.</exception>
    public async Task<IReadOnlyList<EffectiveApiRoleResponse>> ExecuteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetUserWithApiRolesById(id, cancellationToken)
            ?? throw new NotFoundException($"User '{id}' was not found.");

        var directIds = user.ApiRoles.Select(apiRole => apiRole.Id).ToHashSet();

        return user.GetEffectiveApiRoles()
            .Select(apiRole => new EffectiveApiRoleResponse(
                apiRole.Id,
                apiRole.Name,
                apiRole.DisplayName,
                apiRole.ClientId,
                apiRole.Client?.Name ?? string.Empty,
                directIds.Contains(apiRole.Id),
                user.Groups
                    .Where(group => group.ApiRoles.Any(groupApiRole => groupApiRole.Id == apiRole.Id))
                    .OrderBy(group => group.Name, StringComparer.Ordinal)
                    .Select(group => new UserGroupResponse(group.Id, group.Name, group.DisplayName))
                    .ToList()))
            .OrderBy(response => response.ClientName, StringComparer.Ordinal)
            .ThenBy(response => response.ClientId)
            .ThenBy(response => response.Name, StringComparer.Ordinal)
            .ToList();
    }
}
