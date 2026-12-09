// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the Branding, a table with at most one row.
/// </summary>
public sealed class BrandingConfiguration : IEntityTypeConfiguration<Branding>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Branding> builder)
    {
        builder.ToTable("branding", Schemas.Identity, table =>
            table.HasCheckConstraint("ck_branding_singleton", $"\"Id\" = '{Branding.SingletonId}'"));

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.ProductName)
            .IsRequired()
            .HasMaxLength(Branding.ProductNameMaxLength);

        builder.Property(x => x.AccentColor)
            .IsRequired()
            .HasMaxLength(7);

        builder.Property(x => x.NeutralTone)
            .IsRequired();

        builder.Property(x => x.CornerStyle)
            .IsRequired();

        builder.Property(x => x.ColorScheme)
            .IsRequired();

        builder.Property(x => x.Layout)
            .IsRequired();

        builder.Property(x => x.Design)
            .IsRequired();

        builder.Property(x => x.BackgroundPattern)
            .IsRequired();

        // Existing settings keep showing the application. The sentinel is the default itself, so EF still writes false.
        builder.Property(x => x.ShowSignInTarget)
            .IsRequired()
            .HasDefaultValue(true)
            .HasSentinel(true);

        builder.Property(x => x.PrivacyUrl)
            .HasMaxLength(WebLink.MaxLength);

        builder.Property(x => x.TermsUrl)
            .HasMaxLength(WebLink.MaxLength);

        builder.Property(x => x.SupportUrl)
            .HasMaxLength(WebLink.MaxLength);

        builder.Property(x => x.LogoContentType)
            .HasMaxLength(32);

        builder.Property(x => x.BackgroundContentType)
            .HasMaxLength(32);

        builder.Property(x => x.CreatedAt)
            .IsRequired();
    }
}
