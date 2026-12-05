// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Appearance;
using Authora.Core.Application.OAuth.Authorize;
using Authora.Core.Application.OAuth.SignInTarget;

using Microsoft.AspNetCore.WebUtilities;

namespace Authora.Api.Appearance;

/// <summary>
///     Finds the application a User signs in to from the ReturnUrl of the sign-in pages, which points back to the
///     authorization request.
/// </summary>
/// <param name="getSignInTargetService">The Service that looks the application up.</param>
/// <param name="brandingCache">The Branding, which may hide the application.</param>
public sealed class SignInTargetReader(GetSignInTargetService getSignInTargetService, BrandingCache brandingCache)
{
    /// <summary>
    ///     The path of the authorization endpoint, see <c>Pages/OAuth/Authorize.cshtml</c>.
    /// </summary>
    public const string AuthorizePath = "/oauth/authorize";

    /// <summary>
    ///     Finds the application.
    /// </summary>
    /// <param name="returnUrl">The local ReturnUrl of the page, or null.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>
    ///     The application, or null if the ReturnUrl is not an authorization request of a known Client or the Branding
    ///     hides the application.
    /// </returns>
    public async Task<SignInTarget?> ReadAsync(string? returnUrl, CancellationToken cancellationToken = default)
    {
        if (returnUrl is null || !returnUrl.StartsWith(AuthorizePath + "?", StringComparison.Ordinal))
        {
            return null;
        }

        var branding = await brandingCache.GetAsync(cancellationToken);

        if (!branding.ShowSignInTarget)
        {
            return null;
        }

        var query = QueryHelpers.ParseQuery(returnUrl[AuthorizePath.Length..]);
        var request = AuthorizationRequest.FromParameters(name => query.TryGetValue(name, out var values) ? values.ToArray() : []);

        return await getSignInTargetService.ExecuteAsync(request, cancellationToken);
    }
}
