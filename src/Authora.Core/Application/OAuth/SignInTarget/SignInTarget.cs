// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

namespace Authora.Core.Application.OAuth.SignInTarget;

/// <summary>
///     The application a User signs in to, shown on the sign-in and consent pages. Only what an administrator
///     configured for the Client.
/// </summary>
/// <param name="ClientName">The Name of the Client.</param>
/// <param name="Origin">The origin of the registered Redirect URI the User returns to, e.g. https://notes.example.com, or null if it is not known yet.</param>
/// <param name="LogoUrl">The address of the logo of the Client, or null.</param>
/// <param name="ClientUri">The homepage of the application, or null.</param>
/// <param name="PolicyUri">The privacy policy of the application, or null.</param>
/// <param name="TosUri">The terms of service of the application, or null.</param>
public sealed record SignInTarget(
    string ClientName,
    string? Origin,
    string? LogoUrl = null,
    string? ClientUri = null,
    string? PolicyUri = null,
    string? TosUri = null)
{
    /// <summary>
    ///     Whether the application has a privacy policy or terms of service to link.
    /// </summary>
    public bool HasLegalLinks => PolicyUri is not null || TosUri is not null;

    /// <summary>
    ///     The first letter of the name in upper case, shown in place of a logo. A whole text element, so a letter
    ///     with an accent or an emoji is not cut in half.
    /// </summary>
    public string Monogram => string.IsNullOrWhiteSpace(ClientName)
        ? "?"
        : StringInfo.GetNextTextElement(ClientName.TrimStart()).ToUpperInvariant();
}
