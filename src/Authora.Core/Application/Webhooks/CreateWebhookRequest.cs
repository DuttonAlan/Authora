// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     The settings of a new webhook.
/// </summary>
/// <param name="Name">The Name.</param>
/// <param name="Url">The absolute https URL.</param>
/// <param name="EventTypes">The event filters, or null for all events.</param>
/// <param name="Outcome">The outcome filter, or null for both.</param>
public sealed record CreateWebhookRequest(string Name, string Url, IReadOnlyList<string>? EventTypes, AuditOutcome? Outcome);
