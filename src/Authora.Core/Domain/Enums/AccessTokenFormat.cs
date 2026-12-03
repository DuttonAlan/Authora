// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     Defines the format of the Access Tokens an API receives.
/// </summary>
public enum AccessTokenFormat
{
    /// <summary>
    ///     Opaque reference tokens: a random value the API checks at the introspection endpoint (RFC 7662). Revocation
    ///     takes effect immediately.
    /// </summary>
    Opaque = 0,

    /// <summary>
    ///     Signed JWTs (RFC 9068) the API checks offline with the keys of the JWKS. A revoked token stays valid for the
    ///     API until it expires, unless the API also introspects it.
    /// </summary>
    Jwt = 1
}
