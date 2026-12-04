// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to record the proofs in.</param>
public sealed class DpopProofRepository(AuthoraContext context) : IDpopProofRepository
{
    /// <inheritdoc/>
    public async Task<bool> TryRecord(UsedDpopProof proof, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proof);

        var inserted = await context.Database.ExecuteSqlRawAsync(
            UsedDpopProofConfiguration.InsertIfNewSql,
            [proof.Id, proof.ProofHash.Value, proof.ExpiresAt],
            cancellationToken);

        return inserted == 1;
    }
}
