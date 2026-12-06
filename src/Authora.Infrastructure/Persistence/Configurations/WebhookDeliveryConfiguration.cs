// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Authora.Infrastructure.Persistence.Configurations;

/// <summary>
///     Configures the database mapping of webhook deliveries in the <c>audit</c> schema.
/// </summary>
public sealed class WebhookDeliveryConfiguration : IEntityTypeConfiguration<WebhookDelivery>
{
    /// <summary>
    ///     Name of the table in the <c>audit</c> schema.
    /// </summary>
    internal const string TableName = "webhook_deliveries";

    private const string Table = Schemas.Audit + "." + TableName;

    /// <summary>
    ///     Claims up to <c>{1}</c> deliveries that are due at <c>{0}</c> and still pending, by moving their next attempt to
    ///     <c>{2}</c>, and returns them, see <c>WebhookDeliverer</c>. Rows another instance is claiming are skipped
    ///     (<c>FOR UPDATE SKIP LOCKED</c>), so no message is sent twice at once.
    /// </summary>
    internal const string ClaimDueSql =
        "UPDATE " + Table + " SET \"" + nameof(WebhookDelivery.NextAttemptAt) + "\" = {2}"
        + " WHERE \"" + nameof(WebhookDelivery.Id) + "\" IN ("
        + "SELECT \"" + nameof(WebhookDelivery.Id) + "\" FROM " + Table
        + " WHERE \"" + nameof(WebhookDelivery.NextAttemptAt) + "\" <= {0}"
        + " AND \"" + nameof(WebhookDelivery.DeliveredAt) + "\" IS NULL"
        + " AND \"" + nameof(WebhookDelivery.GivenUpAt) + "\" IS NULL"
        + " ORDER BY \"" + nameof(WebhookDelivery.NextAttemptAt) + "\""
        + " LIMIT {1} FOR UPDATE SKIP LOCKED)"
        + " RETURNING *";

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<WebhookDelivery> builder)
    {
        builder.ToTable(TableName, Schemas.Audit);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .ValueGeneratedNever();

        builder.Property(x => x.EventType)
            .IsRequired()
            .HasMaxLength(AuditEvent.TypeMaxLength);

        builder.Property(x => x.LastError)
            .HasMaxLength(WebhookDelivery.LastErrorMaxLength);

        builder.Ignore(x => x.Status);

        // Used to find the due deliveries. Only pending ones are in the index, so it stays small.
        builder.HasIndex(x => x.NextAttemptAt)
            .HasFilter("\"" + nameof(WebhookDelivery.DeliveredAt) + "\" IS NULL AND \"" + nameof(WebhookDelivery.GivenUpAt) + "\" IS NULL");

        // The history of a webhook, and the cleanup of finished deliveries.
        builder.HasIndex(x => new { x.WebhookId, x.CreatedAt });

        // A deleted webhook takes its deliveries with it.
        builder.HasOne<Webhook>()
            .WithMany()
            .HasForeignKey(x => x.WebhookId)
            .OnDelete(DeleteBehavior.Cascade);

        // AuditEventId has no foreign key: the audit events are deleted by the retention, and deliveries are finished by then.
    }
}
