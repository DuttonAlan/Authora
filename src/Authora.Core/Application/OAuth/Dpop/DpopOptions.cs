// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.OAuth.Dpop;

/// <summary>
///     Settings of DPoP (RFC 9449), bound from the section <see cref="SectionName"/>.
/// </summary>
public sealed class DpopOptions
{
    /// <summary>
    ///     The configuration section of the settings.
    /// </summary>
    public const string SectionName = "Authora:Dpop";

    /// <summary>
    ///     Maximum of <see cref="ProofLifetime"/>.
    /// </summary>
    public static readonly TimeSpan MaxProofLifetime = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     How far the <c>iat</c> of a proof may lie in the past or the future. A proof outside this window is
    ///     rejected, and an accepted proof is remembered this long to reject its reuse. Defaults to 60 seconds, at
    ///     least 1 second and at most <see cref="MaxProofLifetime"/>.
    /// </summary>
    public TimeSpan ProofLifetime { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    ///     Whether proofs must contain a server nonce (RFC 9449, Section 8). Defaults to <see langword="false"/>. If
    ///     set, a proof without a valid nonce is answered with <c>use_dpop_nonce</c> and a new nonce in the
    ///     <c>DPoP-Nonce</c> header, so the Client has to send the request again. This limits proofs made in advance,
    ///     e.g. by malware that cannot read the key but can use it to sign.
    /// </summary>
    public bool RequireNonce { get; set; }
}
