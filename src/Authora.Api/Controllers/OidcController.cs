// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Api.Authentication;
using Authora.Api.OAuth;
using Authora.Api.Oidc;
using Authora.Core.Abstractions;
using Authora.Core.Application.Account.SecondFactors;
using Authora.Core.Application.Localization;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.Oidc.Jwks;
using Authora.Core.Application.Oidc.UserInfo;

using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Authora.Api.Controllers;

/// <summary>
///     Provides the OpenID Connect endpoints: discovery, JWKS and UserInfo.
/// </summary>
/// <param name="options">The OAuth settings with the Issuer.</param>
/// <param name="signingKeyProvider">The provider of the published keys.</param>
/// <param name="getUserInfoService">The Service behind the UserInfo endpoint.</param>
/// <param name="secondFactors">The registered second factors, which decide the reachable <c>acr</c> values.</param>
/// <param name="languages">The offered languages, published as <c>ui_locales_supported</c>.</param>
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class OidcController(
    IOptions<OAuthOptions> options,
    ISigningKeyProvider signingKeyProvider,
    GetUserInfoService getUserInfoService,
    SecondFactorRegistry secondFactors,
    SupportedLanguages languages) : ControllerBase
{
    /// <summary>
    ///     How long Clients may cache the discovery document and the JWKS. A new key must be published at least this
    ///     long before it signs, see <see cref="OidcOptions.AdditionalKeyPaths"/>.
    /// </summary>
    public const int MetadataCacheDurationSeconds = 3600;

    /// <summary>
    ///     The discovery document (OpenID Connect Discovery 1.0, Section 4), at the path the specification requires.
    /// </summary>
    /// <returns>200 OK with the OpenID Provider Metadata.</returns>
    [HttpGet("/.well-known/openid-configuration")]
    [EnableCors(OAuthCorsPolicyProvider.MetadataPolicyName)]
    [ResponseCache(Duration = MetadataCacheDurationSeconds, Location = ResponseCacheLocation.Any)]
    public IActionResult Discovery()
    {
        return Ok(DiscoveryDocument.Create(
            options.Value.Issuer,
            secondFactors.All.Select(factor => factor.Method),
            options.Value.RequirePushedAuthorizationRequests,
            languages.All));
    }

    /// <summary>
    ///     The JWKS endpoint (RFC 7517). Publishes the public part of the signing key and of the keys kept for rotation.
    /// </summary>
    /// <returns>200 OK with the JSON Web Key Set.</returns>
    [HttpGet("/.well-known/jwks.json")]
    [EnableCors(OAuthCorsPolicyProvider.MetadataPolicyName)]
    [ResponseCache(Duration = MetadataCacheDurationSeconds, Location = ResponseCacheLocation.Any)]
    public IActionResult Jwks()
    {
        return Ok(JsonWebKeySet.From(signingKeyProvider.PublishedKeys));
    }

    /// <summary>
    ///     The UserInfo endpoint (OpenID Connect Core 1.0, Section 5.3). Returns the claims of the User of the Access
    ///     Token sent as <c>Authorization: Bearer</c> (RFC 6750, Section 2.1), or as <c>Authorization: DPoP</c> with a
    ///     proof of the key it is bound to (RFC 9449, Section 7).
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the claims, 401 for a missing or inactive token or an invalid proof, or 403 without the Scope <c>openid</c>.</returns>
    [HttpGet("/oauth/userinfo")]
    [HttpPost("/oauth/userinfo")]
    [EnableCors(OAuthCorsPolicyProvider.UserInfoPolicyName)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> UserInfo(CancellationToken cancellationToken)
    {
        var request = ResourceAuthorization.Read(Request);

        if (request is null)
        {
            // RFC 6750, Section 3.1: no error code if the request has no token at all.
            ResourceAuthorization.AppendChallenges(Response);
            return Unauthorized();
        }

        try
        {
            return Ok(await getUserInfoService.ExecuteAsync(request, cancellationToken));
        }
        catch (OAuthException exception)
        {
            if (exception.Error == OAuthErrors.InsufficientScope)
            {
                ResourceAuthorization.AppendErrorChallenge(HttpContext, request.IsDpop, exception.Error, exception.Message, $"scope=\"{OidcScopes.OpenId}\"");
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            ResourceAuthorization.AppendErrorChallenge(HttpContext, request.IsDpop, exception.Error, exception.Message);
            return Unauthorized();
        }
    }
}
