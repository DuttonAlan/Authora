// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the Client, including its Secrets and Redirect URIs.
/// </summary>
public sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.ToTable("clients", Schemas.Identity);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(Client.NameMaxLength);

        builder.Property(x => x.AccessTokenTTL)
            .IsRequired();

        builder.Property(x => x.RefreshTokenTTL)
            .IsRequired();

        builder.Property(x => x.Type)
            .IsRequired();

        builder.Property(x => x.AllowedGrantTypes)
            .IsRequired();

        builder.Property(x => x.Status)
            .IsRequired();

        builder.Property(x => x.IsFirstParty)
            .IsRequired();

        builder.Property(x => x.IsPkceOptional)
            .IsRequired();

        builder.Ignore(x => x.RequiresPkce);

        builder.Property(x => x.RequiresMfa)
            .IsRequired();

        builder.Property(x => x.RequiresPushedAuthorizationRequests)
            .IsRequired();

        builder.Property(x => x.RequiresDpop)
            .IsRequired();

        builder.Property(x => x.BackchannelLogoutUri)
            .HasMaxLength(Client.BackchannelLogoutUriMaxLength);

        builder.Property(x => x.ClientUri)
            .HasMaxLength(WebLink.MaxLength);

        builder.Property(x => x.PolicyUri)
            .HasMaxLength(WebLink.MaxLength);

        builder.Property(x => x.TosUri)
            .HasMaxLength(WebLink.MaxLength);

        builder.Property(x => x.BackchannelLogoutSessionRequired)
            .IsRequired();

        builder.Property(x => x.ResourceIdentifier)
            .HasMaxLength(Client.ResourceIdentifierMaxLength);

        // Unique, so a resource parameter names exactly one API. PostgreSQL allows any number of NULLs.
        builder.HasIndex(x => x.ResourceIdentifier)
            .IsUnique();

        builder.Property(x => x.RequiresResourceIndicator)
            .IsRequired();

        builder.Property(x => x.AccessTokenFormat)
            .IsRequired();

        builder.Property(x => x.MaxAccessTokenLifetime)
            .IsRequired()
            .HasDefaultValue(Client.DefaultMaxAccessTokenLifetime);

        builder.Ignore(x => x.IsApi);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.HasMany(x => x.Secrets)
            .WithOne()
            .HasForeignKey(x => x.ClientId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Secrets)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(x => x.RedirectUris, redirectUri =>
        {
            redirectUri.ToTable("client_redirect_uris", Schemas.Identity);

            redirectUri.WithOwner()
                .HasForeignKey("ClientId");

            redirectUri.Property(x => x.Value)
                .HasColumnName("Uri")
                .IsRequired()
                .HasMaxLength(2048);

            redirectUri.HasKey("ClientId", nameof(RedirectUri.Value));
        });

        builder.Navigation(x => x.RedirectUris)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(x => x.PostLogoutRedirectUris, redirectUri =>
        {
            redirectUri.ToTable("client_post_logout_redirect_uris", Schemas.Identity);

            redirectUri.WithOwner()
                .HasForeignKey("ClientId");

            redirectUri.Property(x => x.Value)
                .HasColumnName("Uri")
                .IsRequired()
                .HasMaxLength(2048);

            redirectUri.HasKey("ClientId", nameof(RedirectUri.Value));
        });

        builder.Navigation(x => x.PostLogoutRedirectUris)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(x => x.AllowedScopes)
            .WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "ClientScope",
                right => right.HasOne<Scope>().WithMany().HasForeignKey("ScopeId").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<Client>().WithMany().HasForeignKey("ClientId").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("client_scopes", Schemas.Identity);
                    join.HasKey("ClientId", "ScopeId");
                });

        builder.Navigation(x => x.AllowedScopes)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(x => x.ServedScopes)
            .WithMany()
            .UsingEntity<Dictionary<string, object>>(
                "ClientServedScope",
                right => right.HasOne<Scope>().WithMany().HasForeignKey("ScopeId").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<Client>().WithMany().HasForeignKey("ClientId").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("client_served_scopes", Schemas.Identity);
                    join.HasKey("ClientId", "ScopeId");
                });

        builder.Navigation(x => x.ServedScopes)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
