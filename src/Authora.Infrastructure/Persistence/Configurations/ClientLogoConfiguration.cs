// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the logos of Clients.
/// </summary>
public sealed class ClientLogoConfiguration : IEntityTypeConfiguration<ClientLogo>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ClientLogo> builder)
    {
        builder.ToTable("client_logos", Schemas.Identity);

        builder.HasKey(x => x.ClientId);

        builder.Property(x => x.ClientId)
            .ValueGeneratedNever();

        builder.Property(x => x.Image)
            .IsRequired();

        builder.Property(x => x.ContentType)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(x => x.Version)
            .IsRequired()
            .HasMaxLength(16);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        // The logo goes with its Client.
        builder.HasOne<Client>()
            .WithOne()
            .HasForeignKey<ClientLogo>(x => x.ClientId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
