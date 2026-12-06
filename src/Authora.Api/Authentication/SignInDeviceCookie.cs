// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Api.Authentication;

/// <summary>
///     Keeps the token that identifies a browser in which a User signed in before in a cookie.
/// </summary>
/// <param name="httpContextAccessor">Provides the current request.</param>
internal sealed class SignInDeviceCookie(IHttpContextAccessor httpContextAccessor) : ISignInDeviceAccessor
{
    /// <summary>
    ///     Name of the cookie. The <c>__Host-</c> prefix keeps subdomains from setting it.
    /// </summary>
    public const string Name = "__Host-authora_device";

    /// <inheritdoc/>
    public string? Token => httpContextAccessor.HttpContext?.Request.Cookies[Name];

    /// <inheritdoc/>
    public void Remember(string token, TimeSpan lifetime)
    {
        // Lax, not Strict: the response of an external identity provider is a cross-site navigation.
        httpContextAccessor.HttpContext?.Response.Cookies.Append(Name, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = lifetime,
            IsEssential = true
        });
    }
}
