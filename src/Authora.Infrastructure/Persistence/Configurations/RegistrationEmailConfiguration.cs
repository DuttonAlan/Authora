// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the registration emails sent, counted per address and hour.
/// </summary>
public sealed class RegistrationEmailConfiguration : IEntityTypeConfiguration<RegistrationEmail>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<RegistrationEmail> builder)
    {
        builder.ToTable("registration_emails", Schemas.Auth);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.NormalizedEmail)
            .IsRequired()
            .HasMaxLength(User.EmailMaxLength);

        builder.HasIndex(x => new { x.NormalizedEmail, x.SentAt });

        // Used by the cleanup.
        builder.HasIndex(x => x.SentAt);
    }
}
