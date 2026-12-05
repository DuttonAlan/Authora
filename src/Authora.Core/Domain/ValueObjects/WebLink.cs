// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.ValueObjects;

/// <summary>
///     Checks links that administrators set and that the sign-in pages show to Users, e.g. to a privacy policy.
/// </summary>
/// <remarks>
///     Only absolute HTTPS links, and <c>mailto:</c> where allowed, so a link can never run a script
///     (<c>javascript:</c>) or carry a page of its own (<c>data:</c>).
/// </remarks>
public static class WebLink
{
    /// <summary>
    ///     Maximum length of a link.
    /// </summary>
    public const int MaxLength = 2048;

    /// <summary>
    ///     Checks a link.
    /// </summary>
    /// <param name="value">The link, or null or empty for none.</param>
    /// <param name="what">What the link is, for the message, e.g. "Privacy policy link".</param>
    /// <param name="paramName">The name of the parameter, for the exception.</param>
    /// <param name="allowMailto">Whether a <c>mailto:</c> address is allowed, e.g. for support.</param>
    /// <returns>The trimmed link, or null for none.</returns>
    /// <exception cref="DomainValidationException">Thrown when the link is too long, not absolute or of another scheme.</exception>
    public static string? Normalize(string? value, string what, string paramName, bool allowMailto = false)
    {
        var trimmed = value?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaxLength)
        {
            throw new DomainValidationException($"{what} must not be longer than {MaxLength} characters.", paramName);
        }

        // No user information in HTTPS links, which could disguise the host; a mailto: address always has it.
        var valid = Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && ((uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo))
                || (allowMailto && uri.Scheme == Uri.UriSchemeMailto));

        if (!valid)
        {
            throw new DomainValidationException(
                allowMailto
                    ? $"{what} must be an absolute HTTPS link or a mailto: address."
                    : $"{what} must be an absolute HTTPS link.",
                paramName);
        }

        return trimmed;
    }
}
