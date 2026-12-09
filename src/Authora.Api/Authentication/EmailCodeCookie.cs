// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Api.Authentication;

/// <summary>
///     The cookie that binds a code sent by email to the browser that asked for it. Like the
///     <see cref="PendingSignInCookie"/>, it never signs the browser in by itself.
/// </summary>
internal static class EmailCodeCookie
{
    /// <summary>
    ///     Name of the cookie.
    /// </summary>
    public const string Name = "__Host-authora_email_code";

    /// <summary>
    ///     Reads the token from the request.
    /// </summary>
    /// <param name="request">The current request.</param>
    /// <returns>The token, or null if there is no cookie.</returns>
    public static string? Read(HttpRequest request) => request.Cookies[Name];

    /// <summary>
    ///     Sets the cookie with the token of a new code.
    /// </summary>
    /// <param name="response">The current response.</param>
    /// <param name="token">The plain-text token.</param>
    /// <param name="lifetime">How long the code works.</param>
    public static void Append(HttpResponse response, string token, TimeSpan lifetime)
    {
        var options = CreateOptions();
        options.MaxAge = lifetime;

        response.Cookies.Append(Name, token, options);
    }

    /// <summary>
    ///     Deletes the cookie.
    /// </summary>
    /// <param name="response">The current response.</param>
    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, CreateOptions());

    private static CookieOptions CreateOptions()
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            IsEssential = true
        };
    }
}
