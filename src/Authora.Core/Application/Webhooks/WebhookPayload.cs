// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     The body of a webhook message: <c>{ "id", "type", "timestamp", "data" }</c>. The <c>id</c> is the Id of the
///     audit event, the same as the <c>webhook-id</c> header, so receivers deduplicate by it.
/// </summary>
/// <typeparam name="T">The data, e.g. the audit event as the API shows it.</typeparam>
/// <param name="Id">The Id of the event.</param>
/// <param name="Type">The Type of the event, e.g. <c>user.created</c>.</param>
/// <param name="Timestamp">When the event occurred (UTC).</param>
/// <param name="Data">The event.</param>
public sealed record WebhookPayload<T>(Guid Id, string Type, DateTime Timestamp, T Data);

/// <summary>
///     Serializes webhook bodies.
/// </summary>
public static class WebhookJson
{
    /// <summary>
    ///     The options of the bodies: camelCase names and enums as text, like the API.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    ///     Serializes a body.
    /// </summary>
    /// <typeparam name="T">The data.</typeparam>
    /// <param name="payload">The body.</param>
    /// <returns>The UTF-8 bytes, sent as they are and signed as they are.</returns>
    public static byte[] Serialize<T>(WebhookPayload<T> payload)
    {
        ArgumentNullException.ThrowIfNull(payload);

        return JsonSerializer.SerializeToUtf8Bytes(payload, Options);
    }
}
