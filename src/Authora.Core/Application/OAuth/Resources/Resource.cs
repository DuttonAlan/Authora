// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.OAuth.Resources;

/// <summary>
///     A resource an Access Token can be meant for (RFC 8707): an API, or Authora itself.
/// </summary>
/// <param name="Id">The Id of the API's Client, or <see cref="AuthoraResource.Id"/> for Authora.</param>
/// <param name="Identifier">
///     The Resource Identifier, or the Client Id as text for a Client that is in an audience without being an API (any
///     more).
/// </param>
/// <param name="ServedScopes">
///     The Scope Names the resource serves: the served Scopes of the API, or the System Scopes for Authora.
/// </param>
/// <param name="AccessTokenFormat">
///     The format of Access Tokens meant only for this resource, see <see cref="Client.AccessTokenFormat"/>. Always
///     <see cref="AccessTokenFormat.Opaque"/> for Authora, so revocation takes effect immediately at the admin API
///     and UserInfo.
/// </param>
/// <param name="MaxAccessTokenLifetime">
///     The longest lifetime of a JWT Access Token for the resource, see <see cref="Client.MaxAccessTokenLifetime"/>.
/// </param>
public sealed record Resource(
    Guid Id,
    string Identifier,
    IReadOnlySet<string> ServedScopes,
    AccessTokenFormat AccessTokenFormat = AccessTokenFormat.Opaque,
    int MaxAccessTokenLifetime = Client.MaxAccessTokenTTL)
{
    /// <summary>
    ///     Whether the resource serves at least one of the Scopes.
    /// </summary>
    /// <param name="scopes">The Scope Names.</param>
    /// <returns>True if one of them is served.</returns>
    public bool ServesAny(IEnumerable<string> scopes) => scopes.Any(ServedScopes.Contains);
}

/// <summary>
///     The audience and the Scopes of a new Access Token.
/// </summary>
/// <param name="Scopes">The Scopes of the token, cut to those its audience serves when resources were named.</param>
/// <param name="Audience">The Ids of the Clients the token is meant for, and <see cref="AuthoraResource.Id"/> for Authora.</param>
/// <param name="Resources">
///     The resources of the audience when they were named with <c>resource</c> (now or in the authorization request),
///     or empty for the audience of a token requested without. Decides the format of the token.
/// </param>
public sealed record TokenAudience(IReadOnlyList<string> Scopes, IReadOnlyList<Guid> Audience, IReadOnlyList<Resource> Resources)
{
    /// <summary>
    ///     The API the token is a JWT for (RFC 9068), or <see langword="null"/> for an opaque token. A JWT cannot be
    ///     revoked offline, so it is only issued for an audience of exactly one API that chose
    ///     <see cref="AccessTokenFormat.Jwt"/>, never for several resources, Authora, or the audience of a token
    ///     requested without <c>resource</c>.
    /// </summary>
    public Resource? JwtResource => Resources is [{ AccessTokenFormat: AccessTokenFormat.Jwt } resource]
        && Audience is [var id]
        && id == resource.Id
        ? resource
        : null;
}
