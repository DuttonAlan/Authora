// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the API Role.
/// </summary>
public sealed class ApiRoleConfiguration : IEntityTypeConfiguration<ApiRole>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ApiRole> builder)
    {
        builder.ToTable("api_roles", Schemas.Identity);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(ApiRole.NameMaxLength);

        builder.Property(x => x.DisplayName)
            .IsRequired()
            .HasMaxLength(ApiRole.DisplayNameMaxLength);

        builder.Property(x => x.Description)
            .HasMaxLength(ApiRole.DescriptionMaxLength);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        // Deleted with its API; the assignments to Users and Groups are deleted with the API Role.
        builder.HasOne(x => x.Client)
            .WithMany()
            .HasForeignKey(x => x.ClientId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ClientId, x.Name })
            .IsUnique();
    }
}
