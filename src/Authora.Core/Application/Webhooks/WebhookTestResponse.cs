// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     The result of a test event sent to a webhook. A test does not change the webhook or the deliveries.
/// </summary>
/// <param name="Accepted" example="true">Whether the receiver answered with a 2xx status code.</param>
/// <param name="StatusCode" example="200">The HTTP status code, or null if there was no response.</param>
/// <param name="Error" example="No response within 00:00:05">Why the test was not accepted, or null.</param>
public sealed record WebhookTestResponse(bool Accepted, int? StatusCode, string? Error);
