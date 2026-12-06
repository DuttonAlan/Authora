// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of the outbox of webhooks in the <c>audit</c> schema.
/// </summary>
public sealed class WebhookOutboxConfiguration : IEntityTypeConfiguration<WebhookOutboxEntry>
{
    /// <summary>
    ///     Name of the table in the <c>audit</c> schema.
    /// </summary>
    internal const string TableName = "webhook_outbox";

    /// <summary>
    ///     Claims up to <c>{0}</c> entries, oldest first, until the end of the transaction, see <c>WebhookFanOut</c>.
    ///     Entries another instance has claimed are skipped (<c>FOR UPDATE SKIP LOCKED</c>).
    /// </summary>
    internal const string ClaimSql =
        "SELECT * FROM " + Schemas.Audit + "." + TableName
        + " ORDER BY \"" + nameof(WebhookOutboxEntry.OccurredAt) + "\""
        + " LIMIT {0} FOR UPDATE SKIP LOCKED";

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<WebhookOutboxEntry> builder)
    {
        builder.ToTable(TableName, Schemas.Audit);

        builder.HasKey(x => x.AuditEventId);

        builder.Property(x => x.AuditEventId)
            .ValueGeneratedNever();

        builder.Property(x => x.EventType)
            .IsRequired()
            .HasMaxLength(AuditEvent.TypeMaxLength);

        // The entries are fanned out oldest first.
        builder.HasIndex(x => x.OccurredAt);
    }
}
