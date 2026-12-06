// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     Decides which audit events a webhook receives.
/// </summary>
public static class WebhookFilter
{
    /// <summary>
    ///     Whether an enabled webhook receives an event: the event occurred since the webhook was created or last enabled, its outcome
    ///     is the one filtered for (if any), and its Type matches one of the event type filters (if any). An event type
    ///     filter is a Type (<c>user.created</c>) or an area (<c>user.*</c>, all events starting with <c>user.</c>).
    /// </summary>
    /// <param name="webhook">The webhook.</param>
    /// <param name="eventType">The Type of the event.</param>
    /// <param name="outcome">The outcome of the event.</param>
    /// <param name="occurredAt">When the event occurred (UTC).</param>
    /// <returns>True if the event is delivered to the webhook.</returns>
    public static bool Matches(Webhook webhook, string eventType, AuditOutcome outcome, DateTime occurredAt)
    {
        ArgumentNullException.ThrowIfNull(webhook);

        if (!webhook.IsEnabled || occurredAt < webhook.EventsFrom)
        {
            return false;
        }

        if (webhook.Outcome is { } filteredOutcome && filteredOutcome != outcome)
        {
            return false;
        }

        if (webhook.EventTypes.Length == 0)
        {
            return true;
        }

        foreach (var filter in webhook.EventTypes)
        {
            var matches = filter.EndsWith(".*", StringComparison.Ordinal)
                ? eventType.StartsWith(filter[..^1], StringComparison.Ordinal)
                : eventType == filter;

            if (matches)
            {
                return true;
            }
        }

        return false;
    }
}
