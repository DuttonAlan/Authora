// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Infrastructure.Webhooks;

/// <summary>
///     Log messages of the delivery of audit events to webhooks. The changes of webhooks log from 27001 on (Core).
/// </summary>
internal static partial class WebhookDeliveryLog
{
    [LoggerMessage(EventId = 27101, Level = LogLevel.Error, Message = "A run of the webhook delivery failed; it is retried with the next run.")]
    public static partial void DeliveryFailed(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 27103, Level = LogLevel.Debug, Message = "Delivered audit event {AuditEventId} to webhook {WebhookId} with HTTP {StatusCode}.")]
    public static partial void Delivered(this ILogger logger, Guid auditEventId, Guid webhookId, int statusCode);

    [LoggerMessage(EventId = 27104, Level = LogLevel.Warning, Message = "Delivery of audit event {AuditEventId} to webhook {WebhookId} failed, attempt {Attempts}: {Error}. Retried at {NextAttemptAt}.")]
    public static partial void RetryScheduled(this ILogger logger, Guid auditEventId, Guid webhookId, int attempts, string error, DateTime nextAttemptAt);

    [LoggerMessage(EventId = 27105, Level = LogLevel.Warning, Message = "Delivery of audit event {AuditEventId} to webhook {WebhookId} given up after {Attempts} attempts: {Error}.")]
    public static partial void GivenUp(this ILogger logger, Guid auditEventId, Guid webhookId, int attempts, string error);

    [LoggerMessage(EventId = 27106, Level = LogLevel.Warning, Message = "Webhook {WebhookId} disabled by the delivery: {Reason}.")]
    public static partial void WebhookDisabledByDelivery(this ILogger logger, Guid webhookId, string reason);
}
