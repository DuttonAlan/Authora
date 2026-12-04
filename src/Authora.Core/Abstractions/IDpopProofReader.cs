// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Diagnostics.CodeAnalysis;

using Authora.Core.Application.OAuth.Dpop;

namespace Authora.Core.Abstractions;

/// <summary>
///     Reads DPoP proofs (RFC 9449, Section 4.2): parses the JWT, checks its header and verifies its signature with the
///     public key it carries.
/// </summary>
/// <remarks>
///     Checks only what the proof itself proves: <c>typ</c> is <c>dpop+jwt</c>, <c>alg</c> is one of
///     <see cref="DpopAlgorithms.All"/>, <c>jwk</c> is a public key of that algorithm without private parts, the
///     signature is valid, and the claims <c>jti</c>, <c>htm</c>, <c>htu</c> and <c>iat</c> are present with the right
///     types. Whether the proof fits the request, is fresh and was not used before is checked by
///     <see cref="DpopProofValidator"/>.
/// </remarks>
public interface IDpopProofReader
{
    /// <summary>
    ///     Reads a proof.
    /// </summary>
    /// <param name="proof">The value of the <c>DPoP</c> header: a JWT in the JWS Compact Serialization.</param>
    /// <param name="result">The checked contents of the proof, if it is valid.</param>
    /// <param name="error">Why the proof is invalid, safe to send to the Client, if it is invalid.</param>
    /// <returns>True if the proof is well-formed and correctly signed.</returns>
    public bool TryRead(
        string proof,
        [NotNullWhen(true)] out DpopProof? result,
        [NotNullWhen(false)] out string? error);
}
