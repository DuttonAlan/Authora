// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Oidc;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.OAuth.Claims;

/// <summary>
///     The claims an Access Token carries for the authorization of applications: the User's API Roles for the API it
///     is meant for (<see cref="Roles"/>) and the User's released Groups (<see cref="Groups"/>).
/// </summary>
/// <remarks>
///     <para>
///         Opaque tokens get them live at introspection, JWT Access Tokens when they are issued, see
///         <see cref="ApplicationClaimsReader"/>. Authora's admin Roles and Permissions are never among them.
///     </para>
///     <para>
///         A claim without values is omitted, like the identity claims, see <see cref="IdentityClaims"/>.
///     </para>
/// </remarks>
/// <param name="RoleNames">The Names of the User's API Roles for the API, ordered by Name.</param>
/// <param name="GroupNames">The Names of the User's released Groups, ordered by Name.</param>
public sealed record ApplicationClaims(IReadOnlyList<string> RoleNames, IReadOnlyList<string> GroupNames)
{
    /// <summary>
    ///     The Names of the User's API Roles for the API in the audience of the token, as an array. Only in tokens
    ///     meant for that API, never in ID Tokens, at UserInfo or in tokens without a User.
    /// </summary>
    public const string Roles = "roles";

    /// <summary>
    ///     The Names of the User's released Groups, as an array; the same claim as <see cref="IdentityClaims.Groups"/>.
    ///     Only for Grants with the Scope <see cref="OidcScopes.Groups"/>.
    /// </summary>
    public const string Groups = IdentityClaims.Groups;

    /// <summary>
    ///     No claims, e.g. for a token without a User.
    /// </summary>
    public static readonly ApplicationClaims None = new([], []);

    /// <summary>
    ///     Whether a Grant releases <see cref="Groups"/>: it was approved with the Scope <see cref="OidcScopes.Groups"/>,
    ///     and the Client is still allowed that Scope.
    /// </summary>
    /// <remarks>
    ///     The Grant decides, not the Access Token: a token for an API only carries the Scopes the API serves, and
    ///     System Scopes such as <c>groups</c> are served by Authora alone.
    /// </remarks>
    /// <param name="grantScopes">The Scope Names of the Grant.</param>
    /// <param name="client">The Client of the Grant, with its allowed Scopes loaded.</param>
    /// <returns>True if the Groups are released.</returns>
    public static bool AreGroupsGranted(IEnumerable<string> grantScopes, Client client)
    {
        ArgumentNullException.ThrowIfNull(grantScopes);
        ArgumentNullException.ThrowIfNull(client);

        return grantScopes.Contains(OidcScopes.Groups, StringComparer.Ordinal) && client.IsScopeAllowed(OidcScopes.Groups);
    }

    /// <summary>
    ///     Adds the claims that have values to the claims of a token.
    /// </summary>
    /// <param name="claims">The claims of the token.</param>
    public void AddTo(IDictionary<string, object> claims)
    {
        ArgumentNullException.ThrowIfNull(claims);

        if (RoleNames.Count > 0)
        {
            claims[Roles] = RoleNames;
        }

        if (GroupNames.Count > 0)
        {
            claims[Groups] = GroupNames;
        }
    }
}
