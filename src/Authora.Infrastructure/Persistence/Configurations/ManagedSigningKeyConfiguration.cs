// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the signing keys Authora manages itself.
/// </summary>
public sealed class ManagedSigningKeyConfiguration : IEntityTypeConfiguration<ManagedSigningKey>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ManagedSigningKey> builder)
    {
        builder.ToTable("signing_keys", Schemas.Auth);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.KeyId)
            .IsRequired()
            .HasMaxLength(ManagedSigningKey.KeyIdMaxLength);

        // A kid names one key in the JWKS and in token headers.
        builder.HasIndex(x => x.KeyId)
            .IsUnique();

        builder.Property(x => x.Algorithm)
            .IsRequired()
            .HasMaxLength(ManagedSigningKey.AlgorithmMaxLength);

        builder.Property(x => x.PublicKey)
            .IsRequired()
            .HasMaxLength(ManagedSigningKey.PublicKeyMaxLength);

        builder.Property(x => x.ProtectedPrivateKey)
            .HasMaxLength(ManagedSigningKey.ProtectedPrivateKeyMaxLength);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        // Changes are serialized by the advisory lock of ISigningKeyRepository.BeginKeyChangeAsync. As a second line of
        // defense, saving a key whose schedule changed since it was loaded fails.
        builder.Property(x => x.ActivatesAt)
            .IsRequired()
            .IsConcurrencyToken();

        builder.Property(x => x.RemovedAt)
            .IsConcurrencyToken();

        builder.Ignore(x => x.IsPublished);
    }
}
