// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Abstractions;

/// <summary>
///     Issues and checks the server nonces of DPoP (RFC 9449, Section 8), which Clients put into their proofs when
///     <c>Authora:Dpop:RequireNonce</c> is set, so a proof cannot be made in advance.
/// </summary>
/// <remarks>
///     A nonce is derived from a time window and protected with a key all instances share, so no state is stored and
///     every instance accepts the nonces of the others. A nonce is accepted during its window and the next one.
/// </remarks>
public interface IDpopNonceIssuer
{
    /// <summary>
    ///     Returns the nonce of the current time window, sent to Clients in the <c>DPoP-Nonce</c> header.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns>The nonce: Base64Url characters only.</returns>
    public string GetCurrent(DateTime now);

    /// <summary>
    ///     Checks whether a nonce was issued by Authora for the current or the previous time window.
    /// </summary>
    /// <param name="nonce">The <c>nonce</c> claim of a proof.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns>True if the nonce is still accepted.</returns>
    public bool IsValid(string nonce, DateTime now);
}
