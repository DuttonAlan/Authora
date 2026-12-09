// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the codes sent by email to sign in.
/// </summary>
public sealed class EmailSignInCodeConfiguration : IEntityTypeConfiguration<EmailSignInCode>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<EmailSignInCode> builder)
    {
        builder.ToTable("email_sign_in_codes", Schemas.Auth);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.TokenHash)
            .HasConversion(hash => hash.Value, value => SecretHash.FromHashedValue(value))
            .IsRequired()
            .HasMaxLength(Schemas.HashMaxLength);

        builder.HasIndex(x => x.TokenHash)
            .IsUnique();

        builder.Property(x => x.CodeHash)
            .HasConversion(hash => hash.Value, value => SecretHash.FromHashedValue(value))
            .IsRequired()
            .HasMaxLength(Schemas.HashMaxLength);

        builder.Property(x => x.NormalizedEmail)
            .HasMaxLength(User.EmailMaxLength);

        builder.HasIndex(x => x.ExpiresAt);

        builder.HasIndex(x => new { x.UserId, x.CreatedAt });

        // Null if no code was sent, see EmailSignInCode.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
