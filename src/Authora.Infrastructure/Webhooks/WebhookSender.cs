// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;
using System.Net.Http.Headers;

using Authora.Core.Abstractions;
using Authora.Core.Application.Webhooks;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Options;

namespace Authora.Infrastructure.Webhooks;

/// <summary>
///     Sends a signed message to the URL of a webhook (Standard Webhooks): <c>POST</c> with the body as
///     <c>application/json</c>, and the headers <c>webhook-id</c>, <c>webhook-timestamp</c> and <c>webhook-signature</c>.
/// </summary>
/// <remarks>
///     A 2xx response counts as accepted. A redirect is not followed. While a rotated secret is still valid, the message
///     is signed with both secrets. Neither the secret nor the body is ever logged or returned.
/// </remarks>
/// <param name="httpClientFactory">Creates the HTTP client <see cref="HttpClientName"/>.</param>
/// <param name="secretProtector">Decrypts the secrets.</param>
/// <param name="options">The timeout and the allowed schemes.</param>
public sealed class WebhookSender(
    IHttpClientFactory httpClientFactory,
    IWebhookSecretProtector secretProtector,
    IOptions<WebhookOptions> options) : IWebhookSender
{
    /// <summary>
    ///     Name of the HTTP client that sends the messages: <see cref="WebhookOptions.Timeout"/>, no automatic redirects.
    /// </summary>
    public const string HttpClientName = "Authora.Webhooks";

    /// <inheritdoc/>
    public async Task<WebhookSendResult> SendAsync(
        Webhook webhook,
        Guid messageId,
        DateTime now,
        byte[] body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(webhook);
        ArgumentNullException.ThrowIfNull(body);

        var settings = options.Value;

        if (!IsAllowedScheme(webhook.Url, settings))
        {
            return new WebhookSendResult(null, "The URL does not use https");
        }

        var secrets = GetSecrets(webhook, now);

        if (secrets is null)
        {
            return new WebhookSendResult(null, "The secret could not be decrypted");
        }

        var timestamp = new DateTimeOffset(now, TimeSpan.Zero).ToUnixTimeSeconds();

        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(webhook.Url, UriKind.Absolute)) { Content = content };
        request.Headers.Add("webhook-id", messageId.ToString("D"));
        request.Headers.Add("webhook-timestamp", timestamp.ToString(CultureInfo.InvariantCulture));
        request.Headers.Add("webhook-signature", WebhookSignature.CreateSignatureHeader(secrets, messageId.ToString("D"), timestamp, body));

        using var http = httpClientFactory.CreateClient(HttpClientName);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);

            var statusCode = (int)response.StatusCode;

            return response.IsSuccessStatusCode
                ? new WebhookSendResult(statusCode, null)
                : new WebhookSendResult(statusCode, $"HTTP {statusCode}");
        }
        catch (HttpRequestException exception)
        {
            return new WebhookSendResult(null, exception.Message);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new WebhookSendResult(null, $"No response within {settings.Timeout}");
        }
    }

    /// <summary>
    ///     The secrets to sign with: the current one, and the previous one while it is valid. Null if one cannot be decrypted.
    /// </summary>
    private List<string>? GetSecrets(Webhook webhook, DateTime now)
    {
        var current = secretProtector.Unprotect(webhook.ProtectedSecret);

        if (current is null)
        {
            return null;
        }

        var secrets = new List<string> { current };

        if (webhook.PreviousProtectedSecret is not null && webhook.PreviousSecretExpiresAt > now)
        {
            var previous = secretProtector.Unprotect(webhook.PreviousProtectedSecret);

            if (previous is null)
            {
                return null;
            }

            secrets.Add(previous);
        }

        return secrets;
    }

    private static bool IsAllowedScheme(string url, WebhookOptions settings)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var parsed)
            && (parsed.Scheme == Uri.UriSchemeHttps || (settings.AllowHttp && parsed.Scheme == Uri.UriSchemeHttp));
    }
}
