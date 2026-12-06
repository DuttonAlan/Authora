// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Paging;
using Authora.Core.Application.Webhooks;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Defines a contract for the webhooks and the history of their deliveries.
/// </summary>
public interface IWebhookRepository
{
    /// <summary>
    ///     Gets all webhooks, by Name.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The webhooks.</returns>
    public Task<IReadOnlyList<Webhook>> GetWebhooks(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets a webhook to change it. Changes are saved with <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="id">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The webhook, or null if there is none.</returns>
    public Task<Webhook?> GetWebhook(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Adds a webhook. Saved with <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="webhook">The webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    public Task AddWebhook(Webhook webhook, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Removes a webhook with its deliveries. Saved with <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="webhook">The webhook.</param>
    public void RemoveWebhook(Webhook webhook);

    /// <summary>
    ///     Gets one page of the deliveries of a webhook, newest first.
    /// </summary>
    /// <param name="webhookId">Id of the webhook.</param>
    /// <param name="page">The requested page.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The deliveries on the page and their total.</returns>
    public Task<PagedResponse<WebhookDeliveryResponse>> GetDeliveries(
        Guid webhookId,
        PageRequest page,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves the changes of the webhooks, including the audit events recorded with them.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
