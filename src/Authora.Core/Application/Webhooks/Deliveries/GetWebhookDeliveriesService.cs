// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Paging;

namespace Authora.Core.Application.Webhooks.Deliveries;

/// <summary>
///     The Service to get the delivery history of a webhook.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to read the deliveries.</param>
public sealed class GetWebhookDeliveriesService(IWebhookRepository webhookRepository)
{
    /// <summary>
    ///     Gets one page of the deliveries of a webhook, newest first. Delivered and given up deliveries are kept for the retention.
    /// </summary>
    /// <param name="id">Id of the webhook.</param>
    /// <param name="page">The requested page.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The deliveries on the page and their total.</returns>
    /// <exception cref="NotFoundException">Thrown when the webhook does not exist.</exception>
    public async Task<PagedResponse<WebhookDeliveryResponse>> ExecuteAsync(
        Guid id,
        PageRequest page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);

        _ = await webhookRepository.GetWebhook(id, cancellationToken)
            ?? throw new NotFoundException($"Webhook '{id}' was not found.");

        return await webhookRepository.GetDeliveries(id, page, cancellationToken);
    }
}
