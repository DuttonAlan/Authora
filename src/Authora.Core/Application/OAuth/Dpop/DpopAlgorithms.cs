// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.OAuth.Dpop;

/// <summary>
///     The JWS algorithms Authora accepts for DPoP proofs, published as <c>dpop_signing_alg_values_supported</c>. Only
///     asymmetric ones (RFC 9449, Section 4.2): <c>none</c> and MAC algorithms prove nothing.
/// </summary>
public static class DpopAlgorithms
{
    /// <summary>
    ///     ECDSA with P-256 and SHA-256.
    /// </summary>
    public const string ES256 = "ES256";

    /// <summary>
    ///     ECDSA with P-384 and SHA-384.
    /// </summary>
    public const string ES384 = "ES384";

    /// <summary>
    ///     RSASSA-PKCS1-v1_5 with SHA-256.
    /// </summary>
    public const string RS256 = "RS256";

    /// <summary>
    ///     RSASSA-PSS with SHA-256.
    /// </summary>
    public const string PS256 = "PS256";

    /// <summary>
    ///     Every accepted algorithm.
    /// </summary>
    public static readonly IReadOnlyList<string> All = [ES256, ES384, RS256, PS256];
}
