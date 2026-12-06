// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Exceptions;

namespace Authora.Core.Application.Webhooks.Get;

/// <summary>
///     The Service to get a webhook.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to read the webhook.</param>
public sealed class GetWebhookService(IWebhookRepository webhookRepository)
{
    /// <summary>
    ///     Gets a webhook. Never contains its secret.
    /// </summary>
    /// <param name="id">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The webhook.</returns>
    /// <exception cref="NotFoundException">Thrown when the webhook does not exist.</exception>
    public async Task<WebhookResponse> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var webhook = await webhookRepository.GetWebhook(id, cancellationToken)
            ?? throw new NotFoundException($"Webhook '{id}' was not found.");

        return WebhookResponse.From(webhook);
    }
}
