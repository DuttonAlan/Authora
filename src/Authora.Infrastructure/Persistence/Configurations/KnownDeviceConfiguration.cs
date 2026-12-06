// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the browsers in which Users signed in before.
/// </summary>
public sealed class KnownDeviceConfiguration : IEntityTypeConfiguration<KnownDevice>
{
    private const string TableName = "known_devices";

    /// <summary>
    ///     Adds a browser, or resets and extends it if it is already known. Parameters: {0} Id, {1} User Id, {2} token
    ///     hash, {3} expiry. One statement, so two sign-ins at the same time cannot conflict.
    /// </summary>
    internal const string RememberSql =
        "INSERT INTO " + Schemas.Auth + "." + TableName
        + " (\"" + nameof(KnownDevice.Id) + "\", \"" + nameof(KnownDevice.UserId) + "\", \"" + nameof(KnownDevice.TokenHash)
        + "\", \"" + nameof(KnownDevice.FailedCount) + "\", \"" + nameof(KnownDevice.ExpiresAt) + "\")"
        + " VALUES ({0}, {1}, {2}, 0, {3})"
        + " ON CONFLICT (\"" + nameof(KnownDevice.UserId) + "\", \"" + nameof(KnownDevice.TokenHash) + "\") DO UPDATE SET"
        + " \"" + nameof(KnownDevice.FailedCount) + "\" = 0,"
        + " \"" + nameof(KnownDevice.LockoutEndAt) + "\" = NULL,"
        + " \"" + nameof(KnownDevice.ExpiresAt) + "\" = EXCLUDED.\"" + nameof(KnownDevice.ExpiresAt) + "\"";

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<KnownDevice> builder)
    {
        builder.ToTable(TableName, Schemas.Auth);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.TokenHash)
            .HasConversion(hash => hash.Value, value => SecretHash.FromHashedValue(value))
            .IsRequired()
            .HasMaxLength(Schemas.HashMaxLength);

        builder.HasIndex(x => new { x.UserId, x.TokenHash })
            .IsUnique();

        builder.HasIndex(x => x.TokenHash);

        builder.HasIndex(x => x.ExpiresAt);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
