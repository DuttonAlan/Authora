// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Audit.Search;
using Authora.Core.Application.Webhooks;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Telemetry;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Infrastructure.Webhooks;

/// <summary>
///     Sends the due deliveries of audit events to their webhooks, and records the outcome in the delivery and the webhook.
/// </summary>
/// <remarks>
///     <para>
///         Each run claims up to <see cref="WebhookOptions.BatchSize"/> pending deliveries that are due, by moving their next
///         attempt to the end of <see cref="WebhookOptions.ClaimDuration"/>, skipping rows another instance is claiming. If
///         an instance stops while sending, another one takes the deliveries over once the claim ended.
///     </para>
///     <para>
///         A failed attempt is retried with a delay that doubles each time. After <see cref="WebhookOptions.MaxAttempts"/>
///         attempts, or once the event is older than <see cref="WebhookOptions.MaxAge"/>, it is given up. A receiver that
///         answers <c>410 Gone</c> disables its webhook. After <see cref="WebhookOptions.MaxConsecutiveFailures"/> deliveries
///         given up in a row, the webhook is disabled too, with an audit event. Deliveries of a disabled or deleted webhook are
///         given up without being sent, and so are events that occurred before the webhook was last enabled.
///     </para>
///     <para>
///         The failure count is saved with a concurrency token on the webhook. When another instance changed it in the
///         meantime, the whole batch is not saved: its deliveries stay claimed until the claim ends, and are sent again.
///         That is allowed, as delivery is at least once.
///     </para>
///     <para>
///         Deliveries are not audited one by one, which would produce more audit events for every event delivered; the
///         metric and the logs record them.
///     </para>
/// </remarks>
/// <param name="context">The DbContext of the deliveries and the webhooks.</param>
/// <param name="webhookSender">Sends the signed messages.</param>
/// <param name="auditEventRepository">Reads the events that are delivered.</param>
/// <param name="auditLog">Records the webhooks that were disabled.</param>
/// <param name="options">The webhook settings.</param>
/// <param name="metrics">Counts the deliveries by result.</param>
/// <param name="logger">The Logger to record the deliveries.</param>
public sealed class WebhookDeliverer(
    AuthoraContext context,
    IWebhookSender webhookSender,
    IAuditEventRepository auditEventRepository,
    IAuditLog auditLog,
    IOptions<WebhookOptions> options,
    AuthoraMetrics metrics,
    ILogger<WebhookDeliverer> logger)
{
    /// <summary>
    ///     Claims and sends one batch of due deliveries.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the run.</param>
    /// <returns>The number of deliveries claimed; less than the batch size if no more are due.</returns>
    public async Task<int> DeliverDueAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;

        // Tracked, so the outcome of each delivery is saved with one SaveChanges below.
        var claimed = await context.WebhookDeliveries
            .FromSqlRaw(WebhookDeliveryConfiguration.ClaimDueSql, now, settings.BatchSize, now + settings.ClaimDuration)
            .ToListAsync(cancellationToken);

        if (claimed.Count == 0)
        {
            return 0;
        }

        var webhookIds = claimed.Select(delivery => delivery.WebhookId).Distinct().ToList();
        var webhooks = await context.Webhooks
            .Where(webhook => webhookIds.Contains(webhook.Id))
            .ToDictionaryAsync(webhook => webhook.Id, cancellationToken);

        var eventIds = claimed.Select(delivery => delivery.AuditEventId).Distinct().ToList();
        var events = (await auditEventRepository.GetByIds(eventIds, cancellationToken))
            .ToDictionary(auditEvent => auditEvent.Id);

        var sends = new List<(WebhookDelivery Delivery, Webhook Webhook, Task<WebhookSendResult> Result)>();

        foreach (var delivery in claimed)
        {
            if (!webhooks.TryGetValue(delivery.WebhookId, out var webhook))
            {
                // Deleted with its webhook after it was claimed: nothing left to record.
                context.WebhookDeliveries.Remove(delivery);

                continue;
            }

            if (!webhook.IsEnabled)
            {
                GiveUp(delivery, webhook, "The webhook is disabled", now, countsAsFailure: false);

                continue;
            }

            // Checked again, not only when the URL was saved: a plain HTTP URL must not receive events once it is not allowed.
            if (!IsAllowedScheme(webhook.Url, settings))
            {
                GiveUp(delivery, webhook, "The URL does not use https", now, countsAsFailure: true);

                continue;
            }

            if (!events.TryGetValue(delivery.AuditEventId, out var auditEvent))
            {
                GiveUp(delivery, webhook, "The audit event no longer exists", now, countsAsFailure: false);

                continue;
            }

            // Queued before the webhook was disabled, and still pending after it was enabled again: not delivered.
            if (auditEvent.OccurredAt < webhook.EventsFrom)
            {
                GiveUp(delivery, webhook, "The event occurred while the webhook was disabled", now, countsAsFailure: false);

                continue;
            }

            // Measured from when the event occurred, so an event that waited in the outbox during an outage is not given a fresh age.
            if (now - auditEvent.OccurredAt >= settings.MaxAge)
            {
                GiveUp(delivery, webhook, delivery.LastError is null
                    ? $"Older than {settings.MaxAge}"
                    : $"Older than {settings.MaxAge}, last error: {delivery.LastError}", now, countsAsFailure: true);

                continue;
            }

            var body = WebhookJson.Serialize(new WebhookPayload<AuditEventResponse>(auditEvent.Id, auditEvent.Type, auditEvent.OccurredAt, auditEvent));

            sends.Add((delivery, webhook, webhookSender.SendAsync(webhook, delivery.AuditEventId, now, body, cancellationToken)));
        }

        // Sent at the same time, so one slow receiver does not hold up the others for the whole batch.
        await Task.WhenAll(sends.Select(send => send.Result));

        foreach (var (delivery, webhook, result) in sends)
        {
            HandleResult(delivery, webhook, result.Result, now, settings);
        }

        await context.SaveChangesOfExistingRowsAsync(cancellationToken);

        return claimed.Count;
    }

    /// <summary>
    ///     Records the outcome of an attempt: delivered, retried, given up, or the webhook disabled.
    /// </summary>
    private void HandleResult(WebhookDelivery delivery, Webhook webhook, WebhookSendResult result, DateTime now, WebhookOptions settings)
    {
        if (result.IsAccepted)
        {
            delivery.MarkDelivered(result.StatusCode!.Value, now);
            webhook.RecordDelivered();

            metrics.WebhookDelivery(AuthoraMetrics.WebhookDeliveryResults.Delivered);
            logger.Delivered(delivery.AuditEventId, webhook.Id, result.StatusCode.Value);

            return;
        }

        var error = result.Error ?? "No response";

        delivery.RecordAttempt(error, result.StatusCode);

        if (result.StatusCode == 410)
        {
            // Gone for good: the receiver no longer wants events, so the webhook is disabled rather than retried.
            delivery.MarkGivenUp(error, now);
            metrics.WebhookDelivery(AuthoraMetrics.WebhookDeliveryResults.GivenUp);
            logger.GivenUp(delivery.AuditEventId, webhook.Id, delivery.Attempts, error);

            // Another delivery of this batch may have disabled it already.
            if (webhook.IsEnabled)
            {
                DisableWebhook(webhook, WebhookDisableReason.Gone, now);
            }

            return;
        }

        if (delivery.Attempts >= settings.MaxAttempts)
        {
            GiveUp(delivery, webhook, error, now, countsAsFailure: true);

            return;
        }

        var nextAttemptAt = now + WebhookOptions.GetRetryDelay(delivery.Attempts);

        delivery.ScheduleRetry(nextAttemptAt);

        metrics.WebhookDelivery(AuthoraMetrics.WebhookDeliveryResults.Failed);
        logger.RetryScheduled(delivery.AuditEventId, webhook.Id, delivery.Attempts, error, nextAttemptAt);
    }

    /// <summary>
    ///     Gives up a delivery. A webhook with too many deliveries given up in a row is disabled.
    /// </summary>
    private void GiveUp(WebhookDelivery delivery, Webhook webhook, string reason, DateTime now, bool countsAsFailure)
    {
        delivery.MarkGivenUp(reason, now);

        metrics.WebhookDelivery(AuthoraMetrics.WebhookDeliveryResults.GivenUp);
        logger.GivenUp(delivery.AuditEventId, webhook.Id, delivery.Attempts, reason);

        if (!countsAsFailure || !webhook.IsEnabled)
        {
            return;
        }

        webhook.RecordGivenUp();

        if (webhook.ConsecutiveGivenUp >= options.Value.MaxConsecutiveFailures)
        {
            DisableWebhook(webhook, WebhookDisableReason.TooManyFailures, now);
        }
    }

    private void DisableWebhook(Webhook webhook, WebhookDisableReason reason, DateTime now)
    {
        webhook.Disable(reason, now);

        // Staged in this context, so it is saved together with the change.
        auditLog.Record(AuditEntry.ForWebhook(AuditEventTypes.Webhooks.Disabled, webhook.Id, reason.ToString()) with
        {
            Actor = AuditActor.System
        });

        logger.WebhookDisabledByDelivery(webhook.Id, reason.ToString());
    }

    private static bool IsAllowedScheme(string url, WebhookOptions settings)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var parsed)
            && (parsed.Scheme == Uri.UriSchemeHttps || (settings.AllowHttp && parsed.Scheme == Uri.UriSchemeHttp));
    }
}
