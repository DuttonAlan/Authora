// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Account;

/// <summary>
///     Builds the links of invitations.
/// </summary>
public static class InvitationLink
{
    /// <summary>
    ///     Path of the page where an invited User chooses their password.
    /// </summary>
    public const string PagePath = "/account/invitation";

    /// <summary>
    ///     Name of the query parameter with the token.
    /// </summary>
    public const string TokenParameter = "token";

    /// <summary>
    ///     Builds the link to the invitation page.
    /// </summary>
    /// <param name="issuer">The Issuer, see <see cref="OAuth.OAuthOptions.Issuer"/>, without a trailing slash.</param>
    /// <param name="token">The plain-text token of the link.</param>
    /// <returns>The absolute link.</returns>
    public static Uri Create(string issuer, string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuer);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        return new Uri($"{issuer}{PagePath}?{TokenParameter}={Uri.EscapeDataString(token)}", UriKind.Absolute);
    }
}
