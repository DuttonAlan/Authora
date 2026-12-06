// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     An audit event that was committed and still has to be matched against the webhooks. Written in the transaction
///     of the event, so an event whose change was rolled back is never delivered. Removed once the deliveries of the
///     event were created, see <c>WebhookFanOut</c>.
/// </summary>
public sealed class WebhookOutboxEntry
{
    /// <summary>
    ///     Used by EF Core to materialize an entry from the database.
    /// </summary>
    private WebhookOutboxEntry()
    {
    }

    /// <summary>
    ///     Id of the audit event. The primary key: one entry per event.
    /// </summary>
    public Guid AuditEventId { get; private set; }

    /// <summary>
    ///     Type of the event, to match the filters without reading the event.
    /// </summary>
    public string EventType { get; private set; } = null!;

    /// <summary>
    ///     Outcome of the event, to match the filters.
    /// </summary>
    public AuditOutcome Outcome { get; private set; }

    /// <summary>
    ///     When the event occurred (UTC). Webhooks created later do not receive it.
    /// </summary>
    public DateTime OccurredAt { get; private set; }

    /// <summary>
    ///     Creates the entry of an event.
    /// </summary>
    /// <param name="auditEventId">Id of the event.</param>
    /// <param name="eventType">Type of the event.</param>
    /// <param name="outcome">Outcome of the event.</param>
    /// <param name="occurredAt">When the event occurred (UTC).</param>
    /// <returns>The entry.</returns>
    public static WebhookOutboxEntry Create(Guid auditEventId, string eventType, AuditOutcome outcome, DateTime occurredAt)
    {
        UtcGuard.EnsureUtc(occurredAt);
        ArgumentException.ThrowIfNullOrEmpty(eventType);

        return new WebhookOutboxEntry
        {
            AuditEventId = auditEventId,
            EventType = eventType,
            Outcome = outcome,
            OccurredAt = occurredAt
        };
    }
}
