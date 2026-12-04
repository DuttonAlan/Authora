// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the accepted DPoP proofs (RFC 9449), which reject replays.
/// </summary>
public sealed class UsedDpopProofConfiguration : IEntityTypeConfiguration<UsedDpopProof>
{
    /// <summary>
    ///     Name of the table in the <c>auth</c> schema.
    /// </summary>
    internal const string TableName = "dpop_proofs";

    /// <summary>
    ///     Records a proof with the values <c>{0}</c> (Id), <c>{1}</c> (ProofHash) and <c>{2}</c> (ExpiresAt), unless
    ///     the unique index on ProofHash already holds it. Affects one row if the proof is new, none if it is a replay.
    ///     A single statement, so concurrent requests cannot both insert, and a replay leaves no failed entity in the
    ///     DbContext that the next save would retry.
    /// </summary>
    internal const string InsertIfNewSql =
        "INSERT INTO " + Schemas.Auth + "." + TableName
        + " (\"" + nameof(UsedDpopProof.Id) + "\", \"" + nameof(UsedDpopProof.ProofHash) + "\", \"" + nameof(UsedDpopProof.ExpiresAt) + "\")"
        + " VALUES ({0}, {1}, {2}) ON CONFLICT (\"" + nameof(UsedDpopProof.ProofHash) + "\") DO NOTHING";

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<UsedDpopProof> builder)
    {
        builder.ToTable(TableName, Schemas.Auth);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.ProofHash)
            .HasConversion(hash => hash.Value, value => SecretHash.FromHashedValue(value))
            .IsRequired()
            .HasMaxLength(Schemas.HashMaxLength);

        // Rejects a second use of the same proof, also from another instance.
        builder.HasIndex(x => x.ProofHash)
            .IsUnique();

        // Used by the cleanup of expired rows, see ExpiredDataCleaner.
        builder.HasIndex(x => x.ExpiresAt);
    }
}
