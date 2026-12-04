// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.OAuth.Token;

/// <summary>
///     The keys new tokens are bound to with DPoP (RFC 9449), as JWK Thumbprints (RFC 7638).
/// </summary>
/// <param name="AccessTokenKey">The key of the Access Token: that of the request's DPoP proof, or null for a Bearer token.</param>
/// <param name="RefreshTokenKey">
///     The key of the Refresh Token, or null if it is not bound. Only Refresh Tokens of Public Clients are bound
///     (RFC 9449, Section 5): Confidential Clients authenticate on refresh anyway.
/// </param>
public sealed record TokenBinding(string? AccessTokenKey, string? RefreshTokenKey)
{
    /// <summary>
    ///     No binding: Bearer tokens.
    /// </summary>
    public static readonly TokenBinding None = new(null, null);
}
