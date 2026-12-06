// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Webhooks.Test;

/// <summary>
///     The data of a test event.
/// </summary>
/// <param name="WebhookId">Id of the webhook that is tested.</param>
/// <param name="Message">A short text for the receiver.</param>
public sealed record WebhookTestEventData(Guid WebhookId, string Message);

/// <summary>
///     The Service to send a test event to a webhook, synchronously. It does not change the webhook and creates no delivery.
/// </summary>
/// <param name="webhookRepository">An Instance of a IWebhookRepository to load the webhook.</param>
/// <param name="webhookSender">Sends the signed message.</param>
/// <param name="timeProvider">The clock for the timestamp of the message.</param>
/// <param name="logger">The Logger to record the test.</param>
public sealed class TestWebhookService(
    IWebhookRepository webhookRepository,
    IWebhookSender webhookSender,
    TimeProvider timeProvider,
    ILogger<TestWebhookService> logger)
{
    /// <summary>
    ///     Sends a <c>webhook.test</c> event and reports what the receiver answered.
    /// </summary>
    /// <param name="id">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>Whether the receiver accepted the test event, with the status code or the error.</returns>
    /// <exception cref="NotFoundException">Thrown when the webhook does not exist.</exception>
    public async Task<WebhookTestResponse> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var webhook = await webhookRepository.GetWebhook(id, cancellationToken)
            ?? throw new NotFoundException($"Webhook '{id}' was not found.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var messageId = Guid.CreateVersion7();
        var body = WebhookJson.Serialize(new WebhookPayload<WebhookTestEventData>(
            messageId,
            "webhook.test",
            now,
            new WebhookTestEventData(webhook.Id, "This is a test event from Authora.")));

        var result = await webhookSender.SendAsync(webhook, messageId, now, body, cancellationToken);

        logger.WebhookTested(webhook.Id, result.IsAccepted ? "accepted" : result.Error ?? "not accepted");

        return new WebhookTestResponse(result.IsAccepted, result.StatusCode, result.Error);
    }
}
