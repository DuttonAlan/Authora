// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Core.Application.OAuth.Claims;

/// <summary>
///     Reads the <see cref="ApplicationClaims"/> of a User from the database, so they reflect the current assignments.
/// </summary>
/// <param name="apiRoleRepository">An Instance of a IApiRoleRepository to read the API Roles of the User.</param>
/// <param name="groupRepository">An Instance of a IGroupRepository to read the released Groups of the User.</param>
public sealed class ApplicationClaimsReader(IApiRoleRepository apiRoleRepository, IGroupRepository groupRepository)
{
    /// <summary>
    ///     Reads the claims of a User for a token. A User who cannot sign in has none.
    /// </summary>
    /// <param name="userId">Id of the User, or null for a token of a Client for itself, which gets no claims.</param>
    /// <param name="apiId">Id of the API the token is meant for, whose API Roles are read, or null for none.</param>
    /// <param name="includeGroups">Whether to read the released Groups, see <see cref="ApplicationClaims.AreGroupsGranted"/>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The claims.</returns>
    public async Task<ApplicationClaims> ReadAsync(
        Guid? userId,
        Guid? apiId,
        bool includeGroups,
        CancellationToken cancellationToken = default)
    {
        if (userId is not { } user)
        {
            return ApplicationClaims.None;
        }

        IReadOnlyList<string> roles = apiId is { } api
            ? await apiRoleRepository.GetApiRoleNamesOfUser(user, api, cancellationToken)
            : [];

        IReadOnlyList<string> groups = includeGroups
            ? await groupRepository.GetReleasedGroupNamesOfUser(user, cancellationToken)
            : [];

        return new ApplicationClaims(roles, groups);
    }
}
