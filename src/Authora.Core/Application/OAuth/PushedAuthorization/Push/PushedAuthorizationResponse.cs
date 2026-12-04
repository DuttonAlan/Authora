// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Text.Json.Serialization;

namespace Authora.Core.Application.OAuth.PushedAuthorization.Push;

/// <summary>
///     The response of the pushed authorization request endpoint (RFC 9126, Section 2.2).
/// </summary>
/// <param name="RequestUri">The reference the Client sends to the /authorize endpoint with its <c>client_id</c>.</param>
/// <param name="ExpiresIn">Seconds until the reference must have been used.</param>
public sealed record PushedAuthorizationResponse(
    [property: JsonPropertyName("request_uri")] string RequestUri,
    [property: JsonPropertyName("expires_in")] int ExpiresIn);
