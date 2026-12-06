// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Webhooks.SetEnabled;

/// <summary>
///     The Service to enable or disable a webhook. While it is disabled, its due deliveries are given up, so events are
///     neither delivered nor sent later when it is enabled again.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to load and save the webhook.</param>
/// <param name="timeProvider">The clock for the time of the change.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class SetWebhookEnabledService(
    IWebhookRepository webhookRepository,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<SetWebhookEnabledService> logger)
{
    /// <summary>
    ///     Enables or disables a webhook. Nothing changes, and nothing is recorded, if it already has that state.
    /// </summary>
    /// <param name="id">Id of the webhook.</param>
    /// <param name="enabled">The new state.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The webhook.</returns>
    /// <exception cref="NotFoundException">Thrown when the webhook does not exist.</exception>
    public async Task<WebhookResponse> ExecuteAsync(Guid id, bool enabled, CancellationToken cancellationToken = default)
    {
        var webhook = await webhookRepository.GetWebhook(id, cancellationToken)
            ?? throw new NotFoundException($"Webhook '{id}' was not found.");

        if (webhook.IsEnabled == enabled)
        {
            return WebhookResponse.From(webhook);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (enabled)
        {
            webhook.Enable(now);

            auditLog.Record(AuditEntry.ForWebhook(AuditEventTypes.Webhooks.Enabled, webhook.Id));

            logger.WebhookEnabled(webhook.Id);
        }
        else
        {
            webhook.Disable(WebhookDisableReason.Manual, now);

            auditLog.Record(AuditEntry.ForWebhook(AuditEventTypes.Webhooks.Disabled, webhook.Id, WebhookDisableReason.Manual.ToString()));

            logger.WebhookDisabled(webhook.Id, WebhookDisableReason.Manual.ToString());
        }

        await webhookRepository.SaveChangesAsync(cancellationToken);

        return WebhookResponse.From(webhook);
    }
}
