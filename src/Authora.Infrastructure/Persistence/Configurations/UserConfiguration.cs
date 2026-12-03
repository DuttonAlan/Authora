// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the User.
/// </summary>
public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", Schemas.Identity);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.Email)
            .IsRequired()
            .HasMaxLength(User.EmailMaxLength);

        builder.Property(x => x.NormalizedEmail)
            .IsRequired()
            .HasMaxLength(User.EmailMaxLength);

        builder.Property(x => x.FirstName)
            .IsRequired()
            .HasMaxLength(User.NameMaxLength);

        builder.Property(x => x.LastName)
            .IsRequired()
            .HasMaxLength(User.NameMaxLength);

        // Null for a User without a password, e.g. one who signed up through an external identity provider.
        builder.Property(x => x.PasswordHash)
            .HasMaxLength(256);

        builder.Property(x => x.State)
            .IsRequired();

        builder.Property(x => x.SecurityStamp)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        // Optimistic concurrency via the PostgreSQL system column xmin: saving a User that another request changed
        // since it was loaded fails instead of overwriting the change (e.g. a sign-in undoing a password reset).
        builder.Property<uint>(UserRepository.VersionProperty)
            .IsRowVersion();

        builder.HasIndex(x => x.NormalizedEmail)
            .IsUnique();

        builder.HasMany(x => x.Roles)
            .WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "UserRole",
                right => right.HasOne<Role>().WithMany().HasForeignKey("RoleId").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<User>().WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("user_roles", Schemas.Identity);
                    join.HasKey("UserId", "RoleId");
                });

        builder.Navigation(x => x.Roles)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(x => x.Groups)
            .WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "GroupMember",
                right => right.HasOne<Group>().WithMany().HasForeignKey("GroupId").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<User>().WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("group_members", Schemas.Identity);
                    join.HasKey("UserId", "GroupId");
                });

        builder.Navigation(x => x.Groups)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(x => x.ApiRoles)
            .WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "UserApiRole",
                right => right.HasOne<ApiRole>().WithMany().HasForeignKey("ApiRoleId").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<User>().WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("user_api_roles", Schemas.Identity);
                    join.HasKey("UserId", "ApiRoleId");
                });

        builder.Navigation(x => x.ApiRoles)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
