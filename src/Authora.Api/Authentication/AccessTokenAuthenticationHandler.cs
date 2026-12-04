// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Claims;
using System.Text.Encodings.Web;

using Authora.Api.Authorization;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.OAuth.Dpop;
using Authora.Core.Application.OAuth.Introspect;
using Authora.Core.Domain;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Authora.Api.Authentication;

/// <summary>
///     Authenticates API requests by an Access Token issued by Authora, sent as <c>Authorization: Bearer</c>
///     (RFC 6750), or as <c>Authorization: DPoP</c> with a proof of the key it is bound to (RFC 9449).
/// </summary>
/// <remarks>
///     The token is checked in the database on every request, like the introspection endpoint does, so a revoked
///     token, a disabled Client or a User who can no longer sign in is rejected right away. A DPoP-bound token is only
///     accepted with the DPoP scheme and a valid proof, see <see cref="ResourceAccessValidator"/>. Cookies are ignored
///     (the admin interface's cookie is turned into a Bearer token before, see AdminUiTokenMiddleware), so the API
///     cannot be called through cross-site requests of a signed-in browser.
/// </remarks>
/// <param name="options">The options of the scheme.</param>
/// <param name="logger">The LoggerFactory of the handler.</param>
/// <param name="encoder">The UrlEncoder of the handler.</param>
/// <param name="resourceAccessValidator">The validator of the Access Token and its DPoP proof.</param>
public sealed class AccessTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ResourceAccessValidator resourceAccessValidator)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>
    ///     Name of the authentication scheme.
    /// </summary>
    public const string SchemeName = "AuthoraBearer";

    // Set while authenticating, read by the challenge: the scheme the token was sent with and why it was rejected.
    private bool _isDpop;

    private string _error = OAuthErrors.InvalidToken;

    /// <inheritdoc/>
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var request = ResourceAuthorization.Read(Request);

        if (request is null)
        {
            return AuthenticateResult.NoResult();
        }

        _isDpop = request.IsDpop;

        if (request.AccessToken.Length == 0)
        {
            return AuthenticateResult.Fail("The Access Token is missing.");
        }

        ValidatedAccessToken accessToken;

        try
        {
            accessToken = await resourceAccessValidator.ValidateAsync(request, Context.RequestAborted);
        }
        catch (OAuthException exception)
        {
            _error = exception.Error;

            return AuthenticateResult.Fail(exception.Message);
        }

        // RFC 8707: a token requested only for other APIs (resource without {Issuer}/api) is not meant for Authora.
        if (!accessToken.IsMeantForAuthora)
        {
            return AuthenticateResult.Fail("The Access Token is not meant for Authora.");
        }

        // Every Permission of the admin API belongs to a User. A token a Client obtained for itself (client_credentials)
        // has none, so it is rejected here, not only by the missing authora.admin Scope.
        if (accessToken.UserId is not { } userId)
        {
            return AuthenticateResult.Fail("The Access Token belongs to no User.");
        }

        var claims = new List<Claim>
        {
            new(AccessTokenClaimTypes.Subject, userId.ToString()),
            new(AccessTokenClaimTypes.ClientId, accessToken.ClientId.ToString())
        };

        claims.AddRange(accessToken.Scopes.Select(scope => new Claim(AccessTokenClaimTypes.Scope, scope)));
        claims.AddRange(accessToken.AuthenticationMethods.Select(method => new Claim(AccessTokenClaimTypes.AuthenticationMethod, method)));

        var identity = new ClaimsIdentity(claims, SchemeName, AccessTokenClaimTypes.Subject, roleType: null);

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    /// <inheritdoc/>
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var result = await HandleAuthenticateOnceSafeAsync();

        Response.StatusCode = StatusCodes.Status401Unauthorized;

        // RFC 6750, Section 3, and RFC 9449, Section 7.1: no error code if no token was sent, then both schemes are
        // offered; otherwise the error under the scheme the token was sent with, or DPoP for errors of the proof.
        if (result.Failure is null)
        {
            ResourceAuthorization.AppendChallenges(Response);
            return;
        }

        ResourceAuthorization.AppendErrorChallenge(Context, _isDpop, _error, description: null);
    }

    /// <inheritdoc/>
    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        var result = await HandleAuthenticateOnceSafeAsync();

        Response.StatusCode = StatusCodes.Status403Forbidden;

        var scheme = _isDpop ? ResourceAuthorization.DpopScheme : ResourceAuthorization.BearerScheme;

        // A missing Scope or second factor can be fixed by the Client with a new token, a missing Permission only by
        // an administrator.
        if (Context.Items.ContainsKey(AdministratorMfaHandler.InsufficientAuthenticationItem))
        {
            // RFC 9470: the Client sends the User to /authorize with these acr_values to get a stronger token.
            Response.Headers.Append(
                HeaderNames.WWWAuthenticate,
                $"{scheme} error=\"insufficient_user_authentication\", error_description=\"Multi-factor authentication is required.\", acr_values=\"{AuthenticationContextClasses.MultiFactor}\"");
        }
        else if (result.Principal?.HasClaim(AccessTokenClaimTypes.Scope, AdminApiScope.Name) == false)
        {
            Response.Headers.Append(
                HeaderNames.WWWAuthenticate,
                $"{scheme} error=\"insufficient_scope\", scope=\"{AdminApiScope.Name}\"");
        }
    }
}
