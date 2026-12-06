// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Webhooks;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Sends one signed webhook message to the URL of a webhook. Implemented in Infrastructure, which makes the HTTP request.
/// </summary>
public interface IWebhookSender
{
    /// <summary>
    ///     Sends a message, signed with the current secret of the webhook and, while it is valid, the previous one.
    /// </summary>
    /// <param name="webhook">The webhook to send to.</param>
    /// <param name="messageId">The <c>webhook-id</c>.</param>
    /// <param name="now">The time of the message (UTC): the <c>webhook-timestamp</c>, and the moment a rotated secret expires.</param>
    /// <param name="body">The body, as UTF-8 JSON.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The outcome. Never contains the secret or the body.</returns>
    public Task<WebhookSendResult> SendAsync(
        Webhook webhook,
        Guid messageId,
        DateTime now,
        byte[] body,
        CancellationToken cancellationToken = default);
}
