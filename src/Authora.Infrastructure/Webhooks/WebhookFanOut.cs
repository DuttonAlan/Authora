// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Webhooks;
using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Authora.Infrastructure.Webhooks;

/// <summary>
///     Matches the committed audit events of the outbox against the enabled webhooks, and writes a pending delivery for
///     every webhook whose filters match.
/// </summary>
/// <remarks>
///     <para>
///         The events are read from <c>audit.webhook_outbox</c>, which the audit log writes in the transaction of each
///         event. A batch claims its entries until its own transaction ends, so several instances never queue the same
///         event twice, and the deliveries and the removal of the entries are committed together.
///     </para>
///     <para>
///         A webhook receives an event only if it occurred since the webhook was created or last enabled, see <see cref="WebhookFilter"/>.
///     </para>
/// </remarks>
/// <param name="context">The DbContext of the outbox and the deliveries.</param>
/// <param name="options">The batch size.</param>
/// <param name="timeProvider">The clock for the time the deliveries are created.</param>
public sealed class WebhookFanOut(
    AuthoraContext context,
    IOptions<WebhookOptions> options,
    TimeProvider timeProvider)
{
    /// <summary>
    ///     Queues the deliveries of one batch of outbox entries.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the run.</param>
    /// <returns>The number of entries handled; less than the batch size if no more are waiting.</returns>
    public async Task<int> FanOutDueAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var entries = await context.WebhookOutboxEntries
            .FromSqlRaw(WebhookOutboxConfiguration.ClaimSql, options.Value.BatchSize)
            .ToListAsync(cancellationToken);

        if (entries.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);

            return 0;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        var webhooks = await context.Webhooks
            .Where(webhook => webhook.IsEnabled)
            .ToListAsync(cancellationToken);

        foreach (var entry in entries)
        {
            foreach (var webhook in webhooks)
            {
                if (WebhookFilter.Matches(webhook, entry.EventType, entry.Outcome, entry.OccurredAt))
                {
                    context.WebhookDeliveries.Add(WebhookDelivery.Create(webhook.Id, entry.AuditEventId, entry.EventType, now));
                }
            }
        }

        context.WebhookOutboxEntries.RemoveRange(entries);

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return entries.Count;
    }
}
