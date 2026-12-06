// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Collections.Concurrent;
using System.Net;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Receives the messages the Api sends to webhook URLs. Tests decide how each URL answers.
/// </summary>
public sealed class FakeWebhookReceiver : HttpMessageHandler
{
    private readonly ConcurrentQueue<ReceivedWebhook> _received = new();

    private readonly ConcurrentDictionary<string, HttpStatusCode> _statusCodes = new(StringComparer.Ordinal);

    /// <summary>
    ///     All messages received so far.
    /// </summary>
    public IReadOnlyList<ReceivedWebhook> Received => [.. _received];

    /// <summary>
    ///     The messages received for a URL.
    /// </summary>
    /// <param name="url">The URL of the webhook.</param>
    /// <returns>The messages, in the order they were received.</returns>
    public IReadOnlyList<ReceivedWebhook> ReceivedFor(string url) => [.. _received.Where(message => message.Url == url)];

    /// <summary>
    ///     Answers messages to a URL with a status code instead of 200 OK.
    /// </summary>
    /// <param name="url">The URL of the webhook.</param>
    /// <param name="statusCode">The status code of the responses.</param>
    public void Respond(string url, HttpStatusCode statusCode) => _statusCodes[url] = statusCode;

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var url = request.RequestUri!.ToString();
        var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);

        _received.Enqueue(new ReceivedWebhook(
            url,
            Header(request, "webhook-id"),
            Header(request, "webhook-timestamp"),
            Header(request, "webhook-signature"),
            request.Content?.Headers.ContentType?.MediaType,
            body));

        return new HttpResponseMessage(_statusCodes.GetValueOrDefault(url, HttpStatusCode.OK));
    }

    private static string? Header(HttpRequestMessage request, string name)
    {
        return request.Headers.TryGetValues(name, out var values) ? string.Join(',', values) : null;
    }
}

/// <summary>
///     A message as the receiver got it.
/// </summary>
/// <param name="Url">The URL it was sent to.</param>
/// <param name="Id">The <c>webhook-id</c> header.</param>
/// <param name="Timestamp">The <c>webhook-timestamp</c> header.</param>
/// <param name="Signature">The <c>webhook-signature</c> header.</param>
/// <param name="MediaType">The media type of the body.</param>
/// <param name="Body">The body as sent.</param>
public sealed record ReceivedWebhook(string Url, string? Id, string? Timestamp, string? Signature, string? MediaType, byte[] Body);
