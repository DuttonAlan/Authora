// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Core.Application.Webhooks.List;

/// <summary>
///     The Service to list the webhooks.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to read the webhooks.</param>
public sealed class ListWebhooksService(IWebhookRepository webhookRepository)
{
    /// <summary>
    ///     Gets all webhooks, by Name. Never contains their secrets.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The webhooks.</returns>
    public async Task<IReadOnlyList<WebhookResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var webhooks = await webhookRepository.GetWebhooks(cancellationToken);

        return webhooks.Select(WebhookResponse.From).ToList();
    }
}
