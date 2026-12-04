// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Records the DPoP proofs that were accepted, so each can be used only once (RFC 9449, Section 11.1).
/// </summary>
public interface IDpopProofRepository
{
    /// <summary>
    ///     Records a proof, unless a proof with the same hash is already recorded. Saved immediately in a statement of
    ///     its own, so the database decides between concurrent requests, also on different instances.
    /// </summary>
    /// <param name="proof">The record of the proof.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>True if the proof was recorded, false if it was used before.</returns>
    public Task<bool> TryRecord(UsedDpopProof proof, CancellationToken cancellationToken = default);
}
