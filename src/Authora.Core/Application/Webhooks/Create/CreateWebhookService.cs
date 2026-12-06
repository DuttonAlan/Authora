// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Webhooks.Create;

/// <summary>
///     The Service to create a webhook. The secret is generated here and returned once.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to save the webhook.</param>
/// <param name="secretProtector">Encrypts the secret, which Authora needs to sign with.</param>
/// <param name="options">The webhook settings.</param>
/// <param name="timeProvider">The clock for the creation time.</param>
/// <param name="auditLog">The audit log to record the creation.</param>
/// <param name="logger">The Logger to record the creation.</param>
public sealed class CreateWebhookService(
    IWebhookRepository webhookRepository,
    IWebhookSecretProtector secretProtector,
    IOptions<WebhookOptions> options,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<CreateWebhookService> logger)
{
    /// <summary>
    ///     Creates an enabled webhook.
    /// </summary>
    /// <param name="request">The settings of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The Id of the webhook and its secret, which is never shown again.</returns>
    /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when a value is invalid.</exception>
    public async Task<CreatedWebhookResponse> ExecuteAsync(CreateWebhookRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        WebhookUrlPolicy.EnsureAllowed(request.Url ?? string.Empty, options.Value.AllowHttp);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var secret = WebhookSignature.GenerateSecret();
        var webhook = Webhook.Create(request.Name, request.Url, request.EventTypes, request.Outcome, secretProtector.Protect(secret), now);

        await webhookRepository.AddWebhook(webhook, cancellationToken);

        auditLog.Record(AuditEntry.ForWebhook(AuditEventTypes.Webhooks.Created, webhook.Id, WebhookDescription.Describe(webhook)));

        await webhookRepository.SaveChangesAsync(cancellationToken);

        logger.WebhookCreated(webhook.Id);

        return new CreatedWebhookResponse(webhook.Id, secret);
    }
}
