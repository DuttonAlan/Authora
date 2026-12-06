// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Webhooks.RotateSecret;

/// <summary>
///     The Service to replace the secret of a webhook. The previous secret stays valid for 24 hours, so the receiver can switch.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to load and save the webhook.</param>
/// <param name="secretProtector">Encrypts the new secret.</param>
/// <param name="timeProvider">The clock for the time of the rotation.</param>
/// <param name="auditLog">The audit log to record the rotation.</param>
/// <param name="logger">The Logger to record the rotation.</param>
public sealed class RotateWebhookSecretService(
    IWebhookRepository webhookRepository,
    IWebhookSecretProtector secretProtector,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<RotateWebhookSecretService> logger)
{
    /// <summary>
    ///     Creates a new secret for a webhook.
    /// </summary>
    /// <param name="id">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The new secret, which is never shown again.</returns>
    /// <exception cref="NotFoundException">Thrown when the webhook does not exist.</exception>
    public async Task<WebhookSecretResponse> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var webhook = await webhookRepository.GetWebhook(id, cancellationToken)
            ?? throw new NotFoundException($"Webhook '{id}' was not found.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var secret = WebhookSignature.GenerateSecret();

        webhook.RotateSecret(secretProtector.Protect(secret), now);

        auditLog.Record(AuditEntry.ForWebhook(
            AuditEventTypes.Webhooks.SecretRotated,
            webhook.Id,
            $"The previous secret is valid until {webhook.PreviousSecretExpiresAt:O}"));

        await webhookRepository.SaveChangesAsync(cancellationToken);

        logger.WebhookSecretRotated(webhook.Id);

        return new WebhookSecretResponse(secret);
    }
}
