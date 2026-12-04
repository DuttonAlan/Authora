// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.OAuth.Claims;
using Authora.Core.Application.OAuth.ClientAuthentication;
using Authora.Core.Application.OAuth.Resources;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.OAuth.Introspect;

/// <summary>
///     The Service behind the introspection endpoint (RFC 7662), which resource servers use to validate tokens.
/// </summary>
/// <remarks>
///     Only enabled Confidential Clients may introspect, so a resource server is registered as a Confidential Client
///     with the Scopes it serves (<see cref="Domain.Entities.Client.ServedScopes"/>). An Access Token is active for
///     the Client it was issued to (with all its Scopes), and for a Client in its audience
///     (<see cref="Domain.Entities.AccessToken.Audience"/>) that serves at least one of its Scopes (with only the
///     served Scopes). For every other Client it is inactive, so a Client cannot learn the User and
///     Scopes of tokens that are not meant for it. Refresh Tokens are only active for the Client they were issued to,
///     because they are never sent to resource servers.
/// </remarks>
/// <param name="clientAuthenticator">The authenticator for the calling Client.</param>
/// <param name="accessTokenValidator">The validator for Access Tokens.</param>
/// <param name="resourceResolver">Returns the Resource Identifiers of the audience, for <c>aud</c>.</param>
/// <param name="applicationClaimsReader">Reads the <c>roles</c> and <c>groups</c> of the User, live.</param>
/// <param name="tokenRepository">An Instance of a ITokenRepository to load Refresh Tokens.</param>
/// <param name="userRepository">An Instance of a IUserRepository to check the User of a Refresh Token.</param>
/// <param name="secretHasher">The hasher to look up tokens.</param>
/// <param name="timeProvider">The TimeProvider for the expiry check.</param>
/// <param name="options">The OAuth settings with the Issuer.</param>
public sealed class IntrospectTokenService(
    ClientAuthenticator clientAuthenticator,
    AccessTokenValidator accessTokenValidator,
    ResourceResolver resourceResolver,
    ApplicationClaimsReader applicationClaimsReader,
    ITokenRepository tokenRepository,
    IUserRepository userRepository,
    ISecretHasher secretHasher,
    TimeProvider timeProvider,
    IOptions<OAuthOptions> options)
{
    /// <summary>
    ///     Authenticates the calling Client and returns whether the token is active.
    /// </summary>
    /// <param name="credentials">The credentials of the calling Client.</param>
    /// <param name="token">The token to introspect.</param>
    /// <param name="tokenTypeHint">The optional <c>token_type_hint</c>, see <see cref="TokenTypeHints"/>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The introspection response.</returns>
    /// <exception cref="OAuthException">Thrown when the Client authentication fails or the token is missing.</exception>
    public async Task<IntrospectionResponse> ExecuteAsync(
        ClientCredentials credentials,
        string? token,
        string? tokenTypeHint,
        CancellationToken cancellationToken = default)
    {
        var client = await clientAuthenticator.AuthenticateAsync(credentials, cancellationToken);

        // Public Clients cannot authenticate, so allowing them would let anyone check tokens.
        if (client.Type != ClientType.Confidential || client.Status == ClientStatus.Disabled)
        {
            throw new OAuthException(OAuthErrors.InvalidClient, "Only enabled Confidential Clients can introspect tokens.");
        }

        if (string.IsNullOrEmpty(token))
        {
            throw new OAuthException(OAuthErrors.InvalidRequest, "The token parameter is required.");
        }

        if (tokenTypeHint == TokenTypeHints.RefreshToken)
        {
            return await IntrospectRefreshTokenAsync(client.Id, token, cancellationToken)
                ?? await IntrospectAccessTokenAsync(client, token, cancellationToken)
                ?? IntrospectionResponse.Inactive;
        }

        return await IntrospectAccessTokenAsync(client, token, cancellationToken)
            ?? await IntrospectRefreshTokenAsync(client.Id, token, cancellationToken)
            ?? IntrospectionResponse.Inactive;
    }

    private async Task<IntrospectionResponse?> IntrospectAccessTokenAsync(Client caller, string token, CancellationToken cancellationToken)
    {
        var accessToken = await accessTokenValidator.ValidateAsync(token, cancellationToken);

        if (accessToken is null)
        {
            return null;
        }

        // The Client the token was issued to already knows everything in it. A resource server only sees tokens meant
        // for it (RFC 8707), and only its own Scopes of them. System Scopes are served by Authora itself, so they never
        // make a foreign token visible, even if an assignment slipped past ServeScopeService.
        var isOwnToken = accessToken.ClientId == caller.Id;

        // Inactive instead of an error, so the caller cannot tell a foreign token from an invalid one.
        if (!isOwnToken && !accessToken.Audience.Contains(caller.Id))
        {
            return null;
        }

        var visibleScopes = isOwnToken
            ? accessToken.Scopes
            : accessToken.Scopes.Where(scope => caller.ServedScopes.Any(served => !served.IsSystem && served.Name == scope)).ToList();

        if (!isOwnToken && visibleScopes.Count == 0)
        {
            return null;
        }

        var audience = await resourceResolver.GetIdentifiersAsync(accessToken.Audience, cancellationToken);

        // Read now, so a changed assignment takes effect at the next introspection. Only an API in the audience
        // learns its own API Roles of the User, never those of other APIs.
        var applicationClaims = await applicationClaimsReader.ReadAsync(
            accessToken.UserId,
            caller.IsApi && accessToken.Audience.Contains(caller.Id) ? caller.Id : null,
            accessToken.GroupsGranted,
            cancellationToken);

        return new IntrospectionResponse(
            Active: true,
            Scope: string.Join(' ', visibleScopes),
            ClientId: accessToken.ClientId.ToString(),
            Subject: accessToken.Subject,
            TokenType: accessToken.JwkThumbprint is null ? Token.TokenResponse.BearerTokenType : Token.TokenResponse.DpopTokenType,
            ExpiresAt: ToUnixTime(accessToken.ExpiresAt),
            IssuedAt: ToUnixTime(accessToken.IssuedAt),
            Issuer: options.Value.Issuer,
            Audience: audience.Count == 0 ? null : audience,
            Roles: applicationClaims.RoleNames.Count == 0 ? null : applicationClaims.RoleNames,
            Groups: applicationClaims.GroupNames.Count == 0 ? null : applicationClaims.GroupNames,
            Confirmation: accessToken.JwkThumbprint is { } jwkThumbprint ? new KeyConfirmation(jwkThumbprint) : null);
    }

    private async Task<IntrospectionResponse?> IntrospectRefreshTokenAsync(Guid callerId, string token, CancellationToken cancellationToken)
    {
        var refreshToken = await tokenRepository.GetRefreshTokenByHash(secretHasher.Hash(token), cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (refreshToken is null
            || refreshToken.Grant!.ClientId != callerId
            || refreshToken.Grant.IsRevoked
            || refreshToken.Grant.IsExpired(now)
            || refreshToken.ConsumedAt is not null
            || refreshToken.IsExpired(now))
        {
            return null;
        }

        var grant = refreshToken.Grant;

        // Only Grants of a User have Refresh Tokens; client_credentials issues none.
        if (grant.UserId is not { } userId)
        {
            return null;
        }

        var user = await userRepository.GetUserById(userId, cancellationToken);

        if (!TokenUserGuard.CanUse(user, grant.SecurityStamp))
        {
            return null;
        }

        return new IntrospectionResponse(
            Active: true,
            Scope: grant.Scope,
            ClientId: grant.ClientId.ToString(),
            Subject: userId.ToString(),
            ExpiresAt: ToUnixTime(refreshToken.ExpiresAt),
            IssuedAt: ToUnixTime(refreshToken.CreatedAt),
            Issuer: options.Value.Issuer);
    }

    private static long ToUnixTime(DateTime value)
    {
        return new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)).ToUnixTimeSeconds();
    }
}
