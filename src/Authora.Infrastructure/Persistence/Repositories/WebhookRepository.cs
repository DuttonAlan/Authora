// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Paging;
using Authora.Core.Application.Webhooks;
using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to read and write the webhooks.</param>
public sealed class WebhookRepository(AuthoraContext context) : IWebhookRepository
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<Webhook>> GetWebhooks(CancellationToken cancellationToken = default)
    {
        return await context.Webhooks
            .AsNoTracking()
            .OrderBy(webhook => webhook.Name)
            .ThenBy(webhook => webhook.Id)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Webhook?> GetWebhook(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Webhooks.FirstOrDefaultAsync(webhook => webhook.Id == id, cancellationToken);
    }

    /// <inheritdoc/>
    public Task AddWebhook(Webhook webhook, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(webhook);

        context.Webhooks.Add(webhook);

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void RemoveWebhook(Webhook webhook)
    {
        ArgumentNullException.ThrowIfNull(webhook);

        context.Webhooks.Remove(webhook);
    }

    /// <inheritdoc/>
    public async Task<PagedResponse<WebhookDeliveryResponse>> GetDeliveries(
        Guid webhookId,
        PageRequest page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);

        var deliveries = context.WebhookDeliveries
            .AsNoTracking()
            .Where(delivery => delivery.WebhookId == webhookId);

        var total = await deliveries.CountAsync(cancellationToken);

        var items = await deliveries
            .OrderByDescending(delivery => delivery.CreatedAt)
            .ThenByDescending(delivery => delivery.Id)
            .Skip(page.Skip)
            .Take(page.Size)
            .ToListAsync(cancellationToken);

        return new PagedResponse<WebhookDeliveryResponse>(
            items.Select(delivery => new WebhookDeliveryResponse(
                delivery.Id,
                delivery.AuditEventId,
                delivery.EventType,
                delivery.Status,
                delivery.Attempts,
                delivery.LastStatusCode,
                delivery.LastError,
                delivery.CreatedAt,
                delivery.NextAttemptAt,
                delivery.DeliveredAt,
                delivery.GivenUpAt)).ToList(),
            total);
    }

    /// <inheritdoc/>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return context.SaveChangesAsync(cancellationToken);
    }
}
