// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     Log messages of changes to webhooks. The delivery of the events logs in the same area, from 27101 on (Infrastructure).
/// </summary>
internal static partial class WebhookLog
{
    [LoggerMessage(EventId = 27001, Level = LogLevel.Information, Message = "Webhook {WebhookId} created.")]
    public static partial void WebhookCreated(this ILogger logger, Guid webhookId);

    [LoggerMessage(EventId = 27002, Level = LogLevel.Information, Message = "Webhook {WebhookId} updated.")]
    public static partial void WebhookUpdated(this ILogger logger, Guid webhookId);

    [LoggerMessage(EventId = 27003, Level = LogLevel.Information, Message = "Webhook {WebhookId} enabled.")]
    public static partial void WebhookEnabled(this ILogger logger, Guid webhookId);

    [LoggerMessage(EventId = 27004, Level = LogLevel.Information, Message = "Webhook {WebhookId} disabled: {Reason}.")]
    public static partial void WebhookDisabled(this ILogger logger, Guid webhookId, string reason);

    [LoggerMessage(EventId = 27005, Level = LogLevel.Information, Message = "The secret of webhook {WebhookId} was rotated.")]
    public static partial void WebhookSecretRotated(this ILogger logger, Guid webhookId);

    [LoggerMessage(EventId = 27006, Level = LogLevel.Information, Message = "Webhook {WebhookId} deleted.")]
    public static partial void WebhookDeleted(this ILogger logger, Guid webhookId);

    [LoggerMessage(EventId = 27007, Level = LogLevel.Information, Message = "Test event sent to webhook {WebhookId}: {Result}.")]
    public static partial void WebhookTested(this ILogger logger, Guid webhookId, string result);
}
