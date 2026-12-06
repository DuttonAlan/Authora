// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     The new settings of a webhook. Replaces the Name, URL and filters.
/// </summary>
/// <param name="Name">The Name.</param>
/// <param name="Url">The absolute https URL.</param>
/// <param name="EventTypes">The event filters, or null for all events.</param>
/// <param name="Outcome">The outcome filter, or null for both.</param>
public sealed record UpdateWebhookRequest(string Name, string Url, IReadOnlyList<string>? EventTypes, AuditOutcome? Outcome);
