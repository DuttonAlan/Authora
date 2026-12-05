// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Application.Clients.SetPresentation;

/// <summary>
///     Represents the request to set the links Users see next to the name of an application on the sign-in and consent
///     pages. All three are replaced; null or an empty string removes a link.
/// </summary>
/// <param name="ClientUri" example="https://notes.example.com">The homepage (client_uri of RFC 7591): an absolute HTTPS link, or null.</param>
/// <param name="PolicyUri" example="https://notes.example.com/privacy">The privacy policy (policy_uri): an absolute HTTPS link, or null.</param>
/// <param name="TosUri" example="https://notes.example.com/terms">The terms of service (tos_uri): an absolute HTTPS link, or null.</param>
public sealed record SetClientPresentationRequest(
    [StringLength(WebLink.MaxLength)] string? ClientUri,
    [StringLength(WebLink.MaxLength)] string? PolicyUri,
    [StringLength(WebLink.MaxLength)] string? TosUri);
