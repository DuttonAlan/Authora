// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Webhooks.Delete;

/// <summary>
///     The Service to delete a webhook. Its deliveries, including the pending ones, are deleted with it.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to load and save the webhook.</param>
/// <param name="auditLog">The audit log to record the deletion.</param>
/// <param name="logger">The Logger to record the deletion.</param>
public sealed class DeleteWebhookService(
    IWebhookRepository webhookRepository,
    IAuditLog auditLog,
    ILogger<DeleteWebhookService> logger)
{
    /// <summary>
    ///     Deletes a webhook.
    /// </summary>
    /// <param name="id">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <exception cref="NotFoundException">Thrown when the webhook does not exist.</exception>
    public async Task ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var webhook = await webhookRepository.GetWebhook(id, cancellationToken)
            ?? throw new NotFoundException($"Webhook '{id}' was not found.");

        webhookRepository.RemoveWebhook(webhook);

        auditLog.Record(AuditEntry.ForWebhook(AuditEventTypes.Webhooks.Deleted, webhook.Id, WebhookDescription.Describe(webhook)));

        await webhookRepository.SaveChangesAsync(cancellationToken);

        logger.WebhookDeleted(webhook.Id);
    }
}
