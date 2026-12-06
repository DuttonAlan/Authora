// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     The outcome of sending one message to a webhook.
/// </summary>
/// <param name="StatusCode">The HTTP status code of the response, or null if there was none.</param>
/// <param name="Error">Why the message was not accepted, or null if it was. Never contains the secret.</param>
public sealed record WebhookSendResult(int? StatusCode, string? Error)
{
    /// <summary>
    ///     Whether the receiver accepted the message with a 2xx status code.
    /// </summary>
    public bool IsAccepted => Error is null && StatusCode is >= 200 and < 300;
}
