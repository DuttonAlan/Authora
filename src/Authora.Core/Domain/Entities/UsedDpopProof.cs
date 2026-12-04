// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Records a DPoP proof (RFC 9449) that was accepted, so the same proof is rejected when it is sent again
///     (Section 11.1). Stored in the database, not in memory, so a proof replayed to another instance is rejected too.
/// </summary>
/// <remarks>
///     Only the hash of the key's thumbprint and the proof's <c>jti</c> is stored, with a unique constraint: of two
///     requests with the same proof, only one can insert it. The record is kept until the proof would be rejected for
///     its age anyway, then the cleanup deletes it.
/// </remarks>
public sealed class UsedDpopProof
{
    /// <summary>
    ///     Used by EF Core to materialize a record from the database.
    /// </summary>
    private UsedDpopProof()
    {
    }

    /// <summary>
    ///     Id of the record.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Hash of the JWK Thumbprint of the proof's key and its <c>jti</c>. Unique.
    /// </summary>
    public SecretHash ProofHash { get; private set; } = null!;

    /// <summary>
    ///     Point in time (UTC) after which the proof is too old to be accepted, so the record is no longer needed.
    /// </summary>
    public DateTime ExpiresAt { get; private set; }

    /// <summary>
    ///     Creates a record of an accepted proof.
    /// </summary>
    /// <param name="proofHash">The hash of the key's thumbprint and the <c>jti</c>.</param>
    /// <param name="expiresAt">When the proof can no longer be accepted (UTC).</param>
    /// <returns>The created record.</returns>
    /// <exception cref="ArgumentException">Thrown when a value is missing or not in UTC.</exception>
    public static UsedDpopProof Create(SecretHash proofHash, DateTime expiresAt)
    {
        ArgumentNullException.ThrowIfNull(proofHash);
        UtcGuard.EnsureUtc(expiresAt);

        return new UsedDpopProof
        {
            ProofHash = proofHash,
            ExpiresAt = expiresAt
        };
    }
}
