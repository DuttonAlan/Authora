// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Text.Json.Serialization;

namespace Authora.Core.Application.OAuth.Introspect;

/// <summary>
///     The response of the introspection endpoint (RFC 7662, Section 2.2). An inactive token only returns
///     <c>{"active": false}</c>, without telling why.
/// </summary>
/// <param name="Active">Whether the token is active.</param>
/// <param name="Scope">The Scopes of the token, space-delimited.</param>
/// <param name="ClientId">The <c>client_id</c> the token was issued to.</param>
/// <param name="Subject">The Id of the User (<c>sub</c>).</param>
/// <param name="TokenType">
///     The type of the token: <c>DPoP</c> for DPoP-bound Access Tokens (RFC 9449, Section 6.2), <c>Bearer</c> for
///     other Access Tokens, null for Refresh Tokens.
/// </param>
/// <param name="ExpiresAt">When the token expires, in seconds since the Unix epoch (<c>exp</c>).</param>
/// <param name="IssuedAt">When the token was issued, in seconds since the Unix epoch (<c>iat</c>).</param>
/// <param name="Issuer">The Issuer Identifier of Authora (<c>iss</c>).</param>
/// <param name="Audience">
///     The audience of an Access Token (<c>aud</c>, RFC 8707): the Resource Identifiers of the APIs it is meant for,
///     <c>{Issuer}/api</c> for Authora, or the Client Id of a Client without Resource Identifier. Always an array;
///     omitted for Refresh Tokens and when empty.
/// </param>
/// <param name="Roles">
///     The User's API Roles for the calling API (<c>roles</c>), read when the token is introspected. Only for an
///     Access Token of a User whose audience contains the caller, an API; omitted otherwise and when empty.
/// </param>
/// <param name="Groups">
///     The User's released Groups (<c>groups</c>), read when the token is introspected. Only for an Access Token of a
///     Grant with the Scope <c>groups</c>; omitted otherwise and when empty.
/// </param>
/// <param name="Confirmation">
///     The key a DPoP-bound Access Token is bound to (<c>cnf</c> with <c>jkt</c>, RFC 9449, Section 6.2). The resource
///     server accepts the token only with a DPoP proof of that key. Omitted for Bearer tokens.
/// </param>
public sealed record IntrospectionResponse(
    [property: JsonPropertyName("active")] bool Active,
    [property: JsonPropertyName("scope"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Scope = null,
    [property: JsonPropertyName("client_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ClientId = null,
    [property: JsonPropertyName("sub"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Subject = null,
    [property: JsonPropertyName("token_type"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TokenType = null,
    [property: JsonPropertyName("exp"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? ExpiresAt = null,
    [property: JsonPropertyName("iat"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? IssuedAt = null,
    [property: JsonPropertyName("iss"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Issuer = null,
    [property: JsonPropertyName("aud"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Audience = null,
    [property: JsonPropertyName("roles"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Roles = null,
    [property: JsonPropertyName("groups"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Groups = null,
    [property: JsonPropertyName("cnf"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] KeyConfirmation? Confirmation = null)
{
    /// <summary>
    ///     The response for a token that is unknown, expired, revoked or may not be introspected by the caller.
    /// </summary>
    public static readonly IntrospectionResponse Inactive = new(false);
}
