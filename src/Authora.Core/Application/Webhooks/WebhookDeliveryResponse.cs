// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     The delivery of one audit event to a webhook.
/// </summary>
/// <param name="Id" example="0199d1a2-7c3e-7b4a-9f10-2c963f66afa6">Id of the delivery.</param>
/// <param name="AuditEventId" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the audit event, the <c>webhook-id</c> of the message.</param>
/// <param name="EventType" example="user.created">Type of the audit event.</param>
/// <param name="Status" example="Pending">Pending, Delivered or GivenUp.</param>
/// <param name="Attempts" example="2">Number of attempts so far.</param>
/// <param name="LastStatusCode" example="503">HTTP status code of the last attempt, or null.</param>
/// <param name="LastError" example="HTTP 503">Why the last attempt failed, or null.</param>
/// <param name="CreatedAt" example="2026-12-06T10:00:00Z">When the delivery was created (UTC).</param>
/// <param name="NextAttemptAt" example="2026-12-06T10:00:20Z">When it is due next (UTC).</param>
/// <param name="DeliveredAt" example="2026-12-06T10:00:20Z">When the receiver accepted it, or null.</param>
/// <param name="GivenUpAt" example="2026-12-07T10:00:00Z">When Authora stopped trying, or null.</param>
public sealed record WebhookDeliveryResponse(
    Guid Id,
    Guid AuditEventId,
    string EventType,
    WebhookDeliveryStatus Status,
    int Attempts,
    int? LastStatusCode,
    string? LastError,
    DateTime CreatedAt,
    DateTime NextAttemptAt,
    DateTime? DeliveredAt,
    DateTime? GivenUpAt);
