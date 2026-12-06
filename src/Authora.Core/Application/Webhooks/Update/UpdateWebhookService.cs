// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Webhooks.Update;

/// <summary>
///     The Service to change the Name, URL and filters of a webhook. The secret and the state are not changed.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to load and save the webhook.</param>
/// <param name="options">The webhook settings.</param>
/// <param name="timeProvider">The clock for the time of the change.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class UpdateWebhookService(
    IWebhookRepository webhookRepository,
    IOptions<WebhookOptions> options,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<UpdateWebhookService> logger)
{
    /// <summary>
    ///     Changes a webhook.
    /// </summary>
    /// <param name="id">Id of the webhook.</param>
    /// <param name="request">The new settings.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The changed webhook.</returns>
    /// <exception cref="NotFoundException">Thrown when the webhook does not exist.</exception>
    /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when a value is invalid.</exception>
    public async Task<WebhookResponse> ExecuteAsync(Guid id, UpdateWebhookRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var webhook = await webhookRepository.GetWebhook(id, cancellationToken)
            ?? throw new NotFoundException($"Webhook '{id}' was not found.");

        WebhookUrlPolicy.EnsureAllowed(request.Url ?? string.Empty, options.Value.AllowHttp);

        webhook.Update(request.Name, request.Url, request.EventTypes, request.Outcome, timeProvider.GetUtcNow().UtcDateTime);

        auditLog.Record(AuditEntry.ForWebhook(AuditEventTypes.Webhooks.Updated, webhook.Id, WebhookDescription.Describe(webhook)));

        await webhookRepository.SaveChangesAsync(cancellationToken);

        logger.WebhookUpdated(webhook.Id);

        return WebhookResponse.From(webhook);
    }
}
