// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     The delivery of one audit event to one webhook. Pending until the receiver answered with a 2xx status code, or
///     until Authora gives up.
/// </summary>
/// <remarks>
///     <para>
///         The rows form the outbox of webhooks in <c>audit.webhook_deliveries</c>. The background delivery sends the
///         pending rows that are due, retries failed ones with a growing delay and records the outcome in the row. Rows
///         that are delivered or given up are kept for the retention, for the delivery history, and then deleted by the cleanup.
///     </para>
///     <para>
///         The Id of the event is the Id of the message (<c>webhook-id</c>), so receivers can deduplicate deliveries that
///         are repeated after a failure.
///     </para>
/// </remarks>
public sealed class WebhookDelivery
{
    /// <summary>
    ///     Maximum length of <see cref="LastError"/>; longer messages are cut.
    /// </summary>
    public const int LastErrorMaxLength = 500;

    /// <summary>
    ///     Used by EF Core to materialize a delivery from the database.
    /// </summary>
    private WebhookDelivery()
    {
    }

    /// <summary>
    ///     Id of the delivery.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Id of the webhook. Deleted with the webhook.
    /// </summary>
    public Guid WebhookId { get; private set; }

    /// <summary>
    ///     Id of the audit event that is delivered, the <c>webhook-id</c> of the message. Deliberately no foreign key.
    /// </summary>
    public Guid AuditEventId { get; private set; }

    /// <summary>
    ///     Type of the audit event, kept for the delivery history.
    /// </summary>
    public string EventType { get; private set; } = null!;

    /// <summary>
    ///     When the delivery was created (UTC).
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>
    ///     When the pending delivery is due (UTC). While an instance sends it, the end of its claim.
    /// </summary>
    public DateTime NextAttemptAt { get; private set; }

    /// <summary>
    ///     Number of sent attempts so far.
    /// </summary>
    public int Attempts { get; private set; }

    /// <summary>
    ///     Why the last attempt failed, or null. Never contains the secret or the payload.
    /// </summary>
    public string? LastError { get; private set; }

    /// <summary>
    ///     The HTTP status code of the last attempt, or null if there was no response.
    /// </summary>
    public int? LastStatusCode { get; private set; }

    /// <summary>
    ///     When the receiver accepted the event (UTC), or null.
    /// </summary>
    public DateTime? DeliveredAt { get; private set; }

    /// <summary>
    ///     When Authora stopped trying (UTC), or null.
    /// </summary>
    public DateTime? GivenUpAt { get; private set; }

    /// <summary>
    ///     The state of the delivery.
    /// </summary>
    public WebhookDeliveryStatus Status => DeliveredAt is not null
        ? WebhookDeliveryStatus.Delivered
        : GivenUpAt is not null ? WebhookDeliveryStatus.GivenUp : WebhookDeliveryStatus.Pending;

    /// <summary>
    ///     Creates a pending delivery that is due right away.
    /// </summary>
    /// <param name="webhookId">Id of the webhook.</param>
    /// <param name="auditEventId">Id of the audit event.</param>
    /// <param name="eventType">Type of the audit event.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns>The created delivery.</returns>
    public static WebhookDelivery Create(Guid webhookId, Guid auditEventId, string eventType, DateTime now)
    {
        UtcGuard.EnsureUtc(now);
        ArgumentException.ThrowIfNullOrEmpty(eventType);

        return new WebhookDelivery
        {
            WebhookId = webhookId,
            AuditEventId = auditEventId,
            EventType = eventType,
            CreatedAt = now,
            NextAttemptAt = now
        };
    }

    /// <summary>
    ///     Records a sent attempt that did not succeed.
    /// </summary>
    /// <param name="error">Why it failed. Cut to <see cref="LastErrorMaxLength"/>.</param>
    /// <param name="statusCode">The HTTP status code, or null without a response.</param>
    public void RecordAttempt(string error, int? statusCode)
    {
        ArgumentException.ThrowIfNullOrEmpty(error);

        Attempts++;
        LastError = error.Length > LastErrorMaxLength ? error[..LastErrorMaxLength] : error;
        LastStatusCode = statusCode;
    }

    /// <summary>
    ///     Schedules the next attempt after a failed one.
    /// </summary>
    /// <param name="nextAttemptAt">When it is due again (UTC).</param>
    public void ScheduleRetry(DateTime nextAttemptAt)
    {
        UtcGuard.EnsureUtc(nextAttemptAt);

        NextAttemptAt = nextAttemptAt;
    }

    /// <summary>
    ///     Records that the receiver accepted the event.
    /// </summary>
    /// <param name="statusCode">The 2xx status code.</param>
    /// <param name="now">The current point in time (UTC).</param>
    public void MarkDelivered(int statusCode, DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        Attempts++;
        LastError = null;
        LastStatusCode = statusCode;
        DeliveredAt = now;
    }

    /// <summary>
    ///     Records that Authora stopped trying, with the reason of the last failure.
    /// </summary>
    /// <param name="error">Why. Cut to <see cref="LastErrorMaxLength"/>.</param>
    /// <param name="now">The current point in time (UTC).</param>
    public void MarkGivenUp(string error, DateTime now)
    {
        UtcGuard.EnsureUtc(now);
        ArgumentException.ThrowIfNullOrEmpty(error);

        LastError = error.Length > LastErrorMaxLength ? error[..LastErrorMaxLength] : error;
        GivenUpAt = now;
    }
}
