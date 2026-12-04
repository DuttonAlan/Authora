// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.OAuth.Dpop;

/// <summary>
///     The contents of a DPoP proof (RFC 9449, Section 4.2) whose header and signature were checked by
///     <see cref="Abstractions.IDpopProofReader"/>.
/// </summary>
/// <param name="JwkThumbprint">The JWK Thumbprint (RFC 7638) of the public key in the <c>jwk</c> header.</param>
/// <param name="Algorithm">The <c>alg</c> of the proof, one of <see cref="DpopAlgorithms.All"/>.</param>
/// <param name="Id">The <c>jti</c>: a unique identifier of the proof.</param>
/// <param name="Method">The <c>htm</c>: the HTTP method of the request.</param>
/// <param name="Uri">The <c>htu</c>: the URI of the request, possibly with query and fragment.</param>
/// <param name="IssuedAt">The <c>iat</c> (UTC).</param>
/// <param name="AccessTokenHash">The <c>ath</c>: the hash of the Access Token, or null if absent.</param>
/// <param name="Nonce">The <c>nonce</c>: a server nonce, or null if absent.</param>
public sealed record DpopProof(
    string JwkThumbprint,
    string Algorithm,
    string Id,
    string Method,
    string Uri,
    DateTime IssuedAt,
    string? AccessTokenHash,
    string? Nonce)
{
    /// <summary>
    ///     Returns a description without the nonce, so it is not written to logs by accident.
    /// </summary>
    /// <returns>A description of the proof.</returns>
    public override string ToString() => $"DpopProof({JwkThumbprint}, {Algorithm}, {Method} {Uri})";
}
