// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the self-registrations that wait for their link to be opened. They refer to
///     no User: the User is only created from them.
/// </summary>
public sealed class PendingRegistrationConfiguration : IEntityTypeConfiguration<PendingRegistration>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<PendingRegistration> builder)
    {
        builder.ToTable("registration_requests", Schemas.Auth);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.TokenHash)
            .HasConversion(hash => hash.Value, value => SecretHash.FromHashedValue(value))
            .IsRequired()
            .HasMaxLength(Schemas.HashMaxLength);

        builder.HasIndex(x => x.TokenHash)
            .IsUnique();

        builder.Property(x => x.Email)
            .IsRequired()
            .HasMaxLength(User.EmailMaxLength);

        builder.Property(x => x.NormalizedEmail)
            .IsRequired()
            .HasMaxLength(User.EmailMaxLength);

        // Used when a confirmation removes the other requests for the address.
        builder.HasIndex(x => x.NormalizedEmail);

        builder.Property(x => x.FirstName)
            .IsRequired()
            .HasMaxLength(User.NameMaxLength);

        builder.Property(x => x.LastName)
            .IsRequired()
            .HasMaxLength(User.NameMaxLength);

        builder.Property(x => x.ReturnUrl)
            .HasMaxLength(PendingRegistration.ReturnUrlMaxLength);

        builder.Property(x => x.Locale)
            .HasMaxLength(User.LocaleMaxLength);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.HasIndex(x => x.ExpiresAt);
    }
}
