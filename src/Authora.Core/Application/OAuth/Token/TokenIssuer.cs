// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.OAuth.Claims;
using Authora.Core.Application.OAuth.Resources;
using Authora.Core.Application.Oidc;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.OAuth.Token;

/// <summary>
///     Generates new Access and Refresh Tokens for a Grant. The tokens still have to be saved.
/// </summary>
/// <remarks>
///     Chooses the format of the Access Token: a JWT (RFC 9068) if it is meant for exactly one API with
///     <see cref="AccessTokenFormat.Jwt"/> (<see cref="TokenAudience.JwtResource"/>), otherwise an opaque random value.
///     Both are stored only as their hash, so revocation and introspection work the same for both.
/// </remarks>
/// <param name="secretGenerator">The generator for the random tokens.</param>
/// <param name="secretHasher">The hasher for the stored tokens.</param>
/// <param name="signingKeyProvider">The provider of the key that signs JWT Access Tokens, the same as for ID Tokens.</param>
/// <param name="options">The OAuth settings with the Issuer.</param>
public sealed class TokenIssuer(
    ISecretGenerator secretGenerator,
    ISecretHasher secretHasher,
    ISigningKeyProvider signingKeyProvider,
    IOptions<OAuthOptions> options)
{
    /// <summary>
    ///     Generates a new Access Token and, if the Client may use Refresh Tokens, a new Refresh Token.
    /// </summary>
    /// <param name="grant">The Grant the tokens belong to. No token expires after it.</param>
    /// <param name="client">The Client the tokens are issued to. Its TTLs are used.</param>
    /// <param name="audience">The Scope Names and the audience of the Access Token, see <see cref="ResourceResolver"/>.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="applicationClaims">
    ///     The <c>roles</c> and <c>groups</c> of the User for a JWT Access Token, see <see cref="ApplicationClaimsReader"/>.
    ///     Ignored for opaque tokens, which get them at introspection.
    /// </param>
    /// <param name="binding">
    ///     The keys the tokens are bound to with DPoP (RFC 9449), or null for Bearer tokens. A bound Access Token has
    ///     the <c>token_type</c> <c>DPoP</c>, and as a JWT the claim <c>cnf</c>.
    /// </param>
    /// <returns>The new tokens and the response for the Client.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the Grant has expired, which the caller checks first.</exception>
    public IssuedTokens Issue(
        Grant grant,
        Client client,
        TokenAudience audience,
        DateTime now,
        ApplicationClaims? applicationClaims = null,
        TokenBinding? binding = null)
    {
        ArgumentNullException.ThrowIfNull(grant);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(audience);

        binding ??= TokenBinding.None;

        if (grant.IsExpired(now))
        {
            throw new InvalidOperationException($"The Grant {grant.Id} has expired, so no tokens can be issued for it.");
        }

        var jwtResource = audience.JwtResource;
        var accessTokenLifetime = TimeSpan.FromSeconds(client.AccessTokenTTL);

        // A JWT cannot be revoked for an API that checks it offline, so the API caps its lifetime.
        if (jwtResource is not null && jwtResource.MaxAccessTokenLifetime < client.AccessTokenTTL)
        {
            accessTokenLifetime = TimeSpan.FromSeconds(jwtResource.MaxAccessTokenLifetime);
        }

        accessTokenLifetime = grant.LimitTokenLifetime(now, accessTokenLifetime);

        var accessTokenId = Guid.CreateVersion7();
        var accessTokenValue = jwtResource is null
            ? secretGenerator.Generate()
            : CreateJwt(
                accessTokenId,
                grant,
                jwtResource,
                audience.Scopes,
                applicationClaims ?? ApplicationClaims.None,
                binding.AccessTokenKey,
                now,
                now + accessTokenLifetime);

        var accessToken = AccessToken.Create(
            grant.Id,
            secretHasher.Hash(accessTokenValue),
            audience.Scopes,
            audience.Audience,
            now,
            accessTokenLifetime,
            accessTokenId);

        if (binding.AccessTokenKey is { } accessTokenKey)
        {
            accessToken.BindToKey(accessTokenKey);
        }

        string? refreshTokenValue = null;
        RefreshToken? refreshToken = null;

        // Only Grants of a User get Refresh Tokens: a Client with client_credentials asks for a new token instead.
        if (grant.HasUser && client.IsGrantTypeAllowed(GrantTypes.RefreshToken))
        {
            refreshTokenValue = secretGenerator.Generate();
            refreshToken = RefreshToken.Create(
                grant.Id,
                secretHasher.Hash(refreshTokenValue),
                now,
                grant.LimitTokenLifetime(now, TimeSpan.FromSeconds(client.RefreshTokenTTL)));

            if (binding.RefreshTokenKey is { } refreshTokenKey)
            {
                refreshToken.BindToKey(refreshTokenKey);
            }
        }

        var response = new TokenResponse(
            accessTokenValue,
            binding.AccessTokenKey is null ? TokenResponse.BearerTokenType : TokenResponse.DpopTokenType,
            (int)accessTokenLifetime.TotalSeconds,
            refreshTokenValue,
            ScopeList.Format(audience.Scopes));

        return new IssuedTokens(accessToken, refreshToken, response);
    }

    /// <summary>
    ///     RFC 9068, Section 2.2: a JWT Access Token with the claims an API needs to authorize the request. No identity
    ///     claims (<c>email</c>, <c>name</c>): they belong in ID Tokens and UserInfo. The User's API Roles for the
    ///     API (<c>roles</c>) and released Groups (<c>groups</c>) as they were when the token was issued. A DPoP-bound
    ///     token names its key in <c>cnf</c> (RFC 9449, Section 6.1), so the API can check the proof offline.
    /// </summary>
    private string CreateJwt(
        Guid accessTokenId,
        Grant grant,
        Resource api,
        IReadOnlyList<string> scopes,
        ApplicationClaims applicationClaims,
        string? jwkThumbprint,
        DateTime now,
        DateTime expiresAt)
    {
        var clientId = grant.ClientId.ToString("D");

        var claims = new Dictionary<string, object>
        {
            ["iss"] = options.Value.Issuer,

            // The User, or the Client itself for client_credentials (RFC 9068, Section 2.2).
            ["sub"] = grant.UserId?.ToString("D") ?? clientId,
            ["aud"] = api.Identifier,
            ["client_id"] = clientId,
            ["iat"] = ToUnixTime(now),
            ["exp"] = ToUnixTime(expiresAt),
            ["jti"] = accessTokenId.ToString("D"),
            ["scope"] = ScopeList.Format(scopes)
        };

        if (jwkThumbprint is not null)
        {
            claims["cnf"] = new Dictionary<string, string> { ["jkt"] = jwkThumbprint };
        }

        if (grant.HasUser)
        {
            // Grants from before the methods were recorded count as a sign-in with the password only.
            IReadOnlyList<string> methods = grant.AuthenticationMethods.Count > 0
                ? grant.AuthenticationMethods
                : [AuthenticationMethods.Password];

            if (grant.AuthenticatedAt is { } authenticatedAt)
            {
                claims["auth_time"] = ToUnixTime(authenticatedAt);
            }

            claims["acr"] = AuthenticationContextClasses.Of(methods);
            claims["amr"] = AuthenticationMethods.ToAmrClaim(methods);

            applicationClaims.AddTo(claims);
        }

        return JsonWebToken.Create(claims, signingKeyProvider.SigningKey, JsonWebToken.AccessTokenType);
    }

    private static long ToUnixTime(DateTime value) => new DateTimeOffset(value, TimeSpan.Zero).ToUnixTimeSeconds();
}

/// <summary>
///     Tokens created by <see cref="TokenIssuer"/>.
/// </summary>
/// <param name="AccessToken">The new Access Token to save.</param>
/// <param name="RefreshToken">The new Refresh Token to save, or null.</param>
/// <param name="Response">The response with the plain-text tokens for the Client.</param>
public sealed record IssuedTokens(AccessToken AccessToken, RefreshToken? RefreshToken, TokenResponse Response);
