// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     A webhook. Never contains its secret.
/// </summary>
/// <param name="Id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
/// <param name="Name" example="SIEM">The Name.</param>
/// <param name="Url" example="https://siem.example.com/hooks/authora">The URL that receives the events.</param>
/// <param name="EventTypes" example="[&quot;user.*&quot;, &quot;account.sign-in&quot;]">The event filters; empty for all events.</param>
/// <param name="Outcome" example="Failed">Only events with this outcome, or null for both.</param>
/// <param name="IsEnabled" example="true">Whether events are delivered.</param>
/// <param name="DisabledReason" example="TooManyFailures">Why the webhook is disabled, or null.</param>
/// <param name="ConsecutiveGivenUp" example="0">Deliveries given up in a row.</param>
/// <param name="PreviousSecretExpiresAt" example="2026-12-07T10:00:00Z">Until when the secret before the last rotation is still accepted, or null.</param>
/// <param name="CreatedAt" example="2026-12-01T09:00:00Z">When the webhook was created (UTC).</param>
/// <param name="UpdatedAt" example="2026-12-02T09:00:00Z">When the webhook was last changed (UTC).</param>
public sealed record WebhookResponse(
    Guid Id,
    string Name,
    string Url,
    IReadOnlyList<string> EventTypes,
    AuditOutcome? Outcome,
    bool IsEnabled,
    WebhookDisableReason? DisabledReason,
    int ConsecutiveGivenUp,
    DateTime? PreviousSecretExpiresAt,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    /// <summary>
    ///     Creates the response of a webhook.
    /// </summary>
    /// <param name="webhook">The webhook.</param>
    /// <returns>The response.</returns>
    public static WebhookResponse From(Webhook webhook) => new(
        webhook.Id,
        webhook.Name,
        webhook.Url,
        webhook.EventTypes,
        webhook.Outcome,
        webhook.IsEnabled,
        webhook.DisabledReason,
        webhook.ConsecutiveGivenUp,
        webhook.PreviousSecretExpiresAt,
        webhook.CreatedAt,
        webhook.UpdatedAt);
}
