// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Registration;

/// <summary>
///     Builds the links that confirm a self-registration.
/// </summary>
public static class RegistrationLink
{
    /// <summary>
    ///     Path of the registration page.
    /// </summary>
    public const string RegisterPath = "/account/register";

    /// <summary>
    ///     Path of the page where the person confirms the registration.
    /// </summary>
    public const string PagePath = "/account/register/confirm";

    /// <summary>
    ///     Path of the sign-in page, linked from the notice that an account exists.
    /// </summary>
    public const string SignInPath = "/account/login";

    /// <summary>
    ///     Path of the "Forgot password?" page, linked from the notice that an account exists.
    /// </summary>
    public const string ForgotPasswordPath = "/account/forgot-password";

    /// <summary>
    ///     Name of the query parameter with the token.
    /// </summary>
    public const string TokenParameter = "token";

    /// <summary>
    ///     Builds the link to the confirmation page.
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
