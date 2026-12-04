// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Text.Json.Serialization;

namespace Authora.Core.Application.OAuth.Introspect;

/// <summary>
///     The <c>cnf</c> (confirmation) claim of a DPoP-bound Access Token (RFC 7800, RFC 9449, Section 6).
/// </summary>
/// <param name="JwkThumbprint">The JWK Thumbprint (RFC 7638) of the key the token is bound to (<c>jkt</c>).</param>
public sealed record KeyConfirmation([property: JsonPropertyName("jkt")] string JwkThumbprint);
