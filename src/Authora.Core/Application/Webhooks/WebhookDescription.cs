// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     Describes a webhook for the audit log. Never contains the URL or the secret.
/// </summary>
public static class WebhookDescription
{
    /// <summary>
    ///     Describes the Name, the event filters and the outcome of a webhook.
    /// </summary>
    /// <param name="webhook">The webhook.</param>
    /// <returns>A short description.</returns>
    public static string Describe(Webhook webhook)
    {
        ArgumentNullException.ThrowIfNull(webhook);

        var events = webhook.EventTypes.Length == 0 ? "all events" : string.Join(", ", webhook.EventTypes);
        var outcome = webhook.Outcome?.ToString() ?? "both outcomes";

        return $"Name '{webhook.Name}', events: {events}, outcome: {outcome}";
    }
}
