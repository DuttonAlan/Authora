// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Diagnostics;

using Authora.Core.Abstractions;
using Authora.Core.Application.Account;
using Authora.Core.Application.Audit;
using Authora.Core.Application.OAuth.Claims;
using Authora.Core.Application.OAuth.ClientAuthentication;
using Authora.Core.Application.OAuth.Dpop;
using Authora.Core.Application.OAuth.Resources;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.SignInPolicies;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Telemetry;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.OAuth.Token;

/// <summary>
///     The Service behind the /token endpoint. Exchanges an Authorization Code or a Refresh Token for new tokens, or
///     issues an Access Token to a Confidential Client for itself (client_credentials).
/// </summary>
/// <param name="clientAuthenticator">The authenticator for the Client.</param>
/// <param name="authorizationCodeRepository">An Instance of a IAuthorizationCodeRepository to load and consume codes.</param>
/// <param name="clientRepository">An Instance of a IClientRepository to check whether the Client was disabled meanwhile.</param>
/// <param name="consentRepository">An Instance of a IConsentRepository to check that the User has not revoked the Consent meanwhile.</param>
/// <param name="tokenRepository">An Instance of a ITokenRepository to store, consume and revoke tokens.</param>
/// <param name="userRepository">An Instance of a IUserRepository to check the User.</param>
/// <param name="sessionRepository">An Instance of a ISessionRepository to check that the Session of a code is still active.</param>
/// <param name="resourceResolver">Decides the audience and the Scopes of new Access Tokens.</param>
/// <param name="tokenIssuer">The issuer for new tokens.</param>
/// <param name="applicationClaimsReader">Reads the <c>roles</c> and <c>groups</c> of the User for JWT Access Tokens.</param>
/// <param name="idTokenIssuer">The issuer for ID Tokens.</param>
/// <param name="dpopProofValidator">Checks the DPoP proof (RFC 9449) of the request, to which the tokens are bound.</param>
/// <param name="secondStepPolicy">Whether multi-factor authentication is required for everyone.</param>
/// <param name="secretHasher">The hasher to look up codes and tokens.</param>
/// <param name="timeProvider">The TimeProvider for expiry checks and new tokens.</param>
/// <param name="auditLog">The audit log to record attacks and tokens of Clients for themselves.</param>
/// <param name="options">The OAuth settings with the lifetime of new Grants.</param>
/// <param name="signInOptions">The sign-in settings with the idle timeout of Sessions.</param>
/// <param name="metrics">Counts issued tokens and detected reuse.</param>
/// <param name="logger">The Logger to record issued tokens and attacks.</param>
public sealed class IssueTokenService(
    ClientAuthenticator clientAuthenticator,
    IAuthorizationCodeRepository authorizationCodeRepository,
    IClientRepository clientRepository,
    IConsentRepository consentRepository,
    ITokenRepository tokenRepository,
    IUserRepository userRepository,
    ISessionRepository sessionRepository,
    ResourceResolver resourceResolver,
    TokenIssuer tokenIssuer,
    ApplicationClaimsReader applicationClaimsReader,
    IdTokenIssuer idTokenIssuer,
    DpopProofValidator dpopProofValidator,
    SecondStepPolicy secondStepPolicy,
    ISecretHasher secretHasher,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    IOptions<OAuthOptions> options,
    IOptions<SignInOptions> signInOptions,
    AuthoraMetrics metrics,
    ILogger<IssueTokenService> logger)
{
    /// <summary>
    ///     Authenticates the Client and exchanges the code or Refresh Token for new tokens.
    /// </summary>
    /// <param name="request">The parameters of the token request.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The new tokens.</returns>
    /// <exception cref="OAuthException">Thrown when the request must be answered with an OAuth error.</exception>
    public async Task<TokenResponse> ExecuteAsync(TokenRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var activity = AuthoraTelemetry.StartActivity(AuthoraTelemetry.Spans.IssueToken);

        try
        {
            var response = await IssueAsync(request, activity, cancellationToken);

            activity.SetResult(AuthoraMetrics.Results.Succeeded);

            return response;
        }
        catch (OAuthException exception)
        {
            activity.SetResult(AuthoraMetrics.Results.Failed);
            activity.SetOAuthError(exception.Error);

            throw;
        }
    }

    private async Task<TokenResponse> IssueAsync(TokenRequest request, Activity? activity, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.GrantType))
        {
            throw new OAuthException(OAuthErrors.InvalidRequest, "The grant_type parameter is required.");
        }

        if (!GrantTypeNames.TryParse(request.GrantType, out var grantType))
        {
            throw new OAuthException(OAuthErrors.UnsupportedGrantType, "Only authorization_code, refresh_token and client_credentials are supported.");
        }

        // Only a supported value: the parameter is chosen by the caller.
        activity?.SetTag(AuthoraTelemetry.Attributes.GrantType, request.GrantType);

        var client = await clientAuthenticator.AuthenticateAsync(request.Credentials, cancellationToken);

        activity?.SetTag(AuthoraTelemetry.Attributes.ClientId, client.Id.ToString());

        // A disabled Client cannot obtain new tokens, not even with a Refresh Token.
        if (client.Status == ClientStatus.Disabled)
        {
            throw new OAuthException(OAuthErrors.InvalidClient, "The Client is disabled.");
        }

        if (!client.IsGrantTypeAllowed(grantType))
        {
            throw new OAuthException(OAuthErrors.UnauthorizedClient, "The Client is not allowed to use this grant_type.");
        }

        // Checked before the code or Refresh Token is used, so an invalid proof does not consume it.
        var dpopKey = await dpopProofValidator.ValidateAsync(
            request.DpopProofs ?? [],
            DpopProofValidator.PostMethod,
            DpopProofValidator.TokenEndpointPath,
            accessToken: null,
            client.Id,
            cancellationToken);

        if (dpopKey is null && client.RequiresDpop)
        {
            logger.DpopRequired(client.Id);
            throw new OAuthException(OAuthErrors.InvalidDpopProof, "The Client must send a DPoP proof with every token request.");
        }

        return grantType switch
        {
            GrantTypes.AuthorizationCode => await ExchangeAuthorizationCodeAsync(client, request, dpopKey, cancellationToken),
            GrantTypes.RefreshToken => await ExchangeRefreshTokenAsync(client, request, dpopKey, cancellationToken),
            _ => await IssueClientCredentialsTokenAsync(client, request, dpopKey, cancellationToken)
        };
    }

    /// <summary>
    ///     RFC 6749, Section 4.4: a Confidential Client obtains an Access Token for itself. The token has no User, no
    ///     Refresh Token and no ID Token, and only Scopes the Client is allowed, never System Scopes: they all need a
    ///     User (<c>openid</c>, <c>profile</c>, <c>email</c>, the admin API).
    /// </summary>
    private async Task<TokenResponse> IssueClientCredentialsTokenAsync(
        Client client,
        TokenRequest request,
        string? dpopKey,
        CancellationToken cancellationToken)
    {
        // The Grant Type cannot be allowed for Public Clients; checked again, because they authenticate without a Secret.
        if (client.Type != ClientType.Confidential)
        {
            throw new OAuthException(OAuthErrors.UnauthorizedClient, "Only Confidential Clients can use client_credentials.");
        }

        var requestedResources = request.Resources ?? [];
        var scopes = GetClientCredentialsScopes(client, request.Scope);

        // With resource, the Scopes are cut to those the named APIs serve, so omitting scope asks for everything the
        // Client may have at these APIs.
        var audience = await resourceResolver.SelectAsync(client, scopes, [], requestedResources, cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var grant = Grant.CreateForClient(
            client,
            audience.Scopes,
            requestedResources.Count > 0 ? audience.Audience : [],
            now,
            TimeSpan.FromSeconds(client.AccessTokenTTL));
        var tokens = tokenIssuer.Issue(grant, client, audience, now, binding: new TokenBinding(dpopKey, RefreshTokenKey: null));

        auditLog.Record(AuditEntry.ForClient(AuditEventTypes.Clients.TokenIssued, client.Id, GetTokenIssuedDetails(grant, audience, dpopKey)) with
        {
            ClientId = client.Id
        });

        await tokenRepository.CreateGrant(grant, tokens.AccessToken, tokens.RefreshToken, cancellationToken);

        // The Client may have been disabled after the status check, see ExchangeAuthorizationCodeAsync.
        if (await clientRepository.IsClientDisabled(client.Id, cancellationToken))
        {
            await tokenRepository.RevokeGrant(grant.Id, now, cancellationToken);
            logger.GrantRevokedForDisabledClient(grant.Id, client.Id);

            throw new OAuthException(OAuthErrors.InvalidClient, "The Client is disabled.");
        }

        logger.ClientCredentialsTokenIssued(grant.Id, client.Id, grant.Scope, FormatAudience(audience.Audience));
        CountIssued(GrantTypeNames.ClientCredentials, tokens, audience, idToken: false);

        return tokens.Response;
    }

    /// <summary>
    ///     The audience as space-delimited Client Ids, for logs and audit events.
    /// </summary>
    private static string FormatAudience(IReadOnlyList<Guid> audience)
    {
        return string.Join(' ', audience);
    }

    /// <summary>
    ///     The Details of <see cref="AuditEventTypes.Clients.TokenIssued"/>. The Scopes come last and are shortened
    ///     visibly, because a Scope list can be longer than <see cref="AuditEvent.DetailsMaxLength"/>. The audience
    ///     holds at most <see cref="ResourceResolver.MaxResources"/> Ids when resources were named, but every serving
    ///     Client otherwise, so only their number is recorded beyond a few. A DPoP-bound token names the thumbprint of
    ///     its key, which is public, never the key.
    /// </summary>
    private static string GetTokenIssuedDetails(Grant grant, TokenAudience audience, string? dpopKey)
    {
        const string Shortened = "…' (shortened)";
        const int MaxListedAudience = 10;

        var audienceText = audience.Audience.Count <= MaxListedAudience
            ? $"audience '{FormatAudience(audience.Audience)}'"
            : $"audience of {audience.Audience.Count} Clients";

        var binding = dpopKey is null ? "Bearer" : $"DPoP-bound to key {dpopKey}";

        var details = $"Grant {grant.Id}, expires at {grant.ExpiresAt:O}, {binding}, {audienceText}, {audience.Scopes.Count} Scopes '{grant.Scope}'";

        return details.Length <= AuditEvent.DetailsMaxLength
            ? details
            : string.Concat(details.AsSpan(0, AuditEvent.DetailsMaxLength - Shortened.Length), Shortened);
    }

    /// <summary>
    ///     The requested Scopes, which must all be allowed and not System Scopes, or all allowed non-system Scopes if
    ///     <c>scope</c> was omitted (RFC 6749, Section 3.3).
    /// </summary>
    private static IReadOnlyList<string> GetClientCredentialsScopes(Client client, string? scope)
    {
        var available = client.AllowedScopes
            .Where(allowed => !allowed.IsSystem)
            .Select(allowed => allowed.Name)
            .ToList();

        if (scope is null)
        {
            if (available.Count == 0)
            {
                throw new OAuthException(OAuthErrors.InvalidScope, "The Client is allowed no Scope it can request for itself.");
            }

            // Many long Scope Names can exceed what a Grant can store; parsed so this fails with invalid_scope.
            return ScopeList.TryParse(string.Join(' ', available.Order(StringComparer.Ordinal)), out var defaults)
                ? defaults
                : throw new OAuthException(
                    OAuthErrors.InvalidScope,
                    $"The Scopes allowed for the Client are longer than {ScopeList.MaxLength} characters together. Request fewer with the scope parameter.");
        }

        if (!ScopeList.TryParse(scope, out var requested))
        {
            throw new OAuthException(OAuthErrors.InvalidScope, $"The scope parameter contains an invalid Scope or is longer than {ScopeList.MaxLength} characters.");
        }

        var notAvailable = requested.FirstOrDefault(name => !available.Contains(name, StringComparer.Ordinal));

        if (notAvailable is not null)
        {
            throw new OAuthException(
                OAuthErrors.InvalidScope,
                $"The Scope {notAvailable} is not allowed for the Client, or needs a User and cannot be used with client_credentials.");
        }

        return requested;
    }

    private async Task<TokenResponse> ExchangeAuthorizationCodeAsync(
        Client client,
        TokenRequest request,
        string? dpopKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.Code))
        {
            throw new OAuthException(OAuthErrors.InvalidRequest, "The code parameter is required.");
        }

        // Whether the code_verifier is required depends on the code, so a missing one is only rejected below.
        if (!string.IsNullOrEmpty(request.CodeVerifier) && !Pkce.IsValidCodeVerifier(request.CodeVerifier))
        {
            throw new OAuthException(OAuthErrors.InvalidRequest, "The code_verifier must be 43 to 128 unreserved characters.");
        }

        var invalidCode = new OAuthException(OAuthErrors.InvalidGrant, "The Authorization Code is invalid, expired or already used.");

        var authorizationCode = await authorizationCodeRepository.GetAuthorizationCodeByHash(
            secretHasher.Hash(request.Code),
            cancellationToken) ?? throw invalidCode;

        if (authorizationCode.ClientId != client.Id)
        {
            logger.TokenOfOtherClient(client.Id, authorizationCode.ClientId);
            throw invalidCode;
        }

        // RFC 9449, Section 10: a code bound with dpop_jkt is only exchanged with a proof of that key. Checked before
        // the code is consumed and before reuse detection, so a stolen code, spent or not, can neither use it up nor
        // revoke the Grant issued from it without the key.
        if (authorizationCode.DpopJkt is { } boundKey && !string.Equals(boundKey, dpopKey, StringComparison.Ordinal))
        {
            logger.DpopKeyMismatch(client.Id, dpopKey, $"Authorization Code {authorizationCode.Id}", boundKey);
            throw new OAuthException(OAuthErrors.InvalidGrant, "The Authorization Code is bound to a key (dpop_jkt), and the token request needs a DPoP proof of that key.");
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        // Consume first, so the code is single-use no matter which of the following checks fails.
        if (!await authorizationCodeRepository.TryConsume(authorizationCode.Id, now, cancellationToken))
        {
            // OAuth 2.1, Section 4.1.3: a code used twice was probably stolen, so revoke the tokens issued from it.
            // Mark first: the request that consumed the code may not have saved its Grant yet, and checks the mark after saving.
            await authorizationCodeRepository.MarkReused(authorizationCode.Id, now, cancellationToken);
            var revoked = await tokenRepository.RevokeGrantsOfAuthorizationCode(authorizationCode.Id, now, cancellationToken);
            logger.AuthorizationCodeReused(authorizationCode.Id, revoked);
            metrics.TokenReuseDetected(AuthoraMetrics.ReuseKinds.AuthorizationCode);
            await RecordCodeReusedAsync(client, authorizationCode, revoked, cancellationToken);

            throw invalidCode;
        }

        if (authorizationCode.IsExpired(now))
        {
            throw invalidCode;
        }

        if (authorizationCode.RedirectUri is not null
            && !string.Equals(authorizationCode.RedirectUri, request.RedirectUri, StringComparison.Ordinal))
        {
            throw new OAuthException(OAuthErrors.InvalidGrant, "The redirect_uri does not match the authorization request.");
        }

        if (authorizationCode.CodeChallenge is not null)
        {
            if (string.IsNullOrEmpty(request.CodeVerifier))
            {
                throw new OAuthException(OAuthErrors.InvalidRequest, "PKCE is required: the code_verifier parameter is missing.");
            }

            if (!Pkce.Verify(request.CodeVerifier, authorizationCode.CodeChallenge))
            {
                throw new OAuthException(OAuthErrors.InvalidGrant, "The code_verifier does not match the code_challenge.");
            }
        }
        else if (!string.IsNullOrEmpty(request.CodeVerifier))
        {
            // OAuth 2.1, Section 4.1.3: a code_verifier for a code issued without code_challenge must be rejected, or an
            // attacker could inject a code obtained without PKCE into a flow that uses it (PKCE downgrade).
            throw new OAuthException(OAuthErrors.InvalidGrant, "The authorization request contained no code_challenge.");
        }
        else if (client.RequiresPkce)
        {
            // PKCE was made required again after the code was issued.
            throw new OAuthException(OAuthErrors.InvalidGrant, "PKCE is required, but the authorization request contained no code_challenge.");
        }

        // Multi-factor authentication was required for the Client or everyone after the code was issued without it.
        if (!AuthenticationContextClasses.Satisfies(authorizationCode.AuthenticationMethods, AuthenticationContextClasses.MultiFactor)
            && (client.RequiresMfa || await secondStepPolicy.IsRequiredForEveryoneAsync(cancellationToken)))
        {
            logger.AuthorizationCodeWithoutMfa(authorizationCode.Id, client.Id);
            throw new OAuthException(OAuthErrors.InvalidGrant, "The Client requires multi-factor authentication, but the User signed in without it.");
        }

        // Locked until the Grant is saved: a sign-out that runs at the same time either ends the Session before the
        // check below, or waits and then revokes the new Grant and notifies the Client (back-channel logout).
        await using var transaction = await sessionRepository.BeginTransactionAsync(cancellationToken);
        await sessionRepository.LockSession(authorizationCode.SessionId, cancellationToken);

        // A code issued before the User signed out must not sign them in again.
        var session = await sessionRepository.GetSessionById(authorizationCode.SessionId, cancellationToken);

        if (session is null
            || session.UserId != authorizationCode.UserId
            || !session.IsActive(now, signInOptions.Value.SessionIdleTimeout))
        {
            logger.AuthorizationCodeOfEndedSession(authorizationCode.Id, authorizationCode.SessionId);
            throw new OAuthException(OAuthErrors.InvalidGrant, "The Session in which the Authorization Code was issued has ended.");
        }

        var user = await userRepository.GetUserById(authorizationCode.UserId, cancellationToken);

        if (!TokenUserGuard.CanUse(user, authorizationCode.SecurityStamp))
        {
            throw invalidCode;
        }

        var scopes = GetScopesStillAllowed(client, authorizationCode.Scopes);

        // The ID Token and the Consent check use all approved Scopes; only the Access Token is cut to its audience.
        var audience = await resourceResolver.SelectAsync(
            client,
            scopes,
            authorizationCode.Resources,
            request.Resources ?? [],
            cancellationToken);

        var grant = Grant.Create(authorizationCode, now, options.Value.GrantLifetime);
        var applicationClaims = await ReadJwtClaimsAsync(grant, client, audience, cancellationToken);
        var tokens = tokenIssuer.Issue(grant, client, audience, now, applicationClaims, GetBinding(client, dpopKey, refreshTokenKey: null));

        await tokenRepository.CreateGrant(grant, tokens.AccessToken, tokens.RefreshToken, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // A reuse detected while this request was running found no Grant to revoke, so revoke it here.
        if (await authorizationCodeRepository.IsReused(authorizationCode.Id, cancellationToken))
        {
            await tokenRepository.RevokeGrant(grant.Id, now, cancellationToken);
            logger.AuthorizationCodeReused(authorizationCode.Id, 1);
            await RecordCodeReusedAsync(client, authorizationCode, 1, cancellationToken);

            throw invalidCode;
        }

        // The Client may have been disabled after the status check above. Disabling revokes only existing Grants,
        // so a Grant saved afterwards must be revoked here, or it would become usable when the Client is enabled again.
        if (await clientRepository.IsClientDisabled(client.Id, cancellationToken))
        {
            await tokenRepository.RevokeGrant(grant.Id, now, cancellationToken);
            logger.GrantRevokedForDisabledClient(grant.Id, client.Id);

            throw new OAuthException(OAuthErrors.InvalidClient, "The Client is disabled.");
        }

        // The User may have revoked the Consent after the code was issued. Checked after saving, like the status of
        // the Client: a revocation committed before this check is seen here, one committed later revokes the Grant.
        if (!client.IsFirstParty && !await HasConsentAsync(authorizationCode, scopes, cancellationToken))
        {
            await tokenRepository.RevokeGrant(grant.Id, now, cancellationToken);
            logger.GrantRevokedForRevokedConsent(grant.Id, client.Id, authorizationCode.UserId);

            throw new OAuthException(OAuthErrors.InvalidGrant, "The User revoked the consent for the Client.");
        }

        logger.GrantCreated(grant.Id, client.Id, authorizationCode.UserId, authorizationCode.Id, FormatAudience(audience.Audience));

        // OpenID Connect Core 1.0, Section 3.1.3.3: an ID Token only for requests with openid that the Client may
        // still use. Not on refresh, which OpenID Connect leaves optional.
        if (!scopes.Contains(OidcScopes.OpenId))
        {
            CountIssued(GrantTypeNames.AuthorizationCode, tokens, audience, idToken: false);

            return tokens.Response;
        }

        var response = tokens.Response with
        {
            IdToken = idTokenIssuer.Issue(user, authorizationCode, session.Sid, scopes, tokens.Response.AccessToken, now)
        };

        CountIssued(GrantTypeNames.AuthorizationCode, tokens, audience, idToken: true);

        return response;
    }

    /// <summary>
    ///     Counts the tokens of a successful request: the Access Token, and the Refresh Token and ID Token if any.
    /// </summary>
    private void CountIssued(string grantType, IssuedTokens tokens, TokenAudience audience, bool idToken)
    {
        metrics.TokenIssued(grantType, AuthoraMetrics.TokenTypes.AccessToken, jwt: audience.JwtResource is not null, dpop: tokens.AccessToken.IsDpopBound);

        if (tokens.RefreshToken is { } refreshToken)
        {
            metrics.TokenIssued(grantType, AuthoraMetrics.TokenTypes.RefreshToken, jwt: false, dpop: refreshToken.JwkThumbprint is not null);
        }

        if (idToken)
        {
            metrics.TokenIssued(grantType, AuthoraMetrics.TokenTypes.IdToken, jwt: true, dpop: false);
        }
    }

    private async Task<TokenResponse> ExchangeRefreshTokenAsync(
        Client client,
        TokenRequest request,
        string? dpopKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
        {
            throw new OAuthException(OAuthErrors.InvalidRequest, "The refresh_token parameter is required.");
        }

        var invalidToken = new OAuthException(OAuthErrors.InvalidGrant, "The Refresh Token is invalid, expired or revoked.");

        var refreshToken = await tokenRepository.GetRefreshTokenByHash(
            secretHasher.Hash(request.RefreshToken),
            cancellationToken) ?? throw invalidToken;

        var grant = refreshToken.Grant!;

        if (grant.ClientId != client.Id)
        {
            logger.TokenOfOtherClient(client.Id, grant.ClientId);
            throw invalidToken;
        }

        // RFC 9449, Section 5: a bound Refresh Token is only exchanged with a proof of its key. Checked before reuse
        // detection and before it is consumed, so a stolen token, spent or not, cannot end the Client's Grant or
        // invalidate the token without the key.
        if (refreshToken.JwkThumbprint is { } boundKey && !string.Equals(boundKey, dpopKey, StringComparison.Ordinal))
        {
            logger.DpopKeyMismatch(client.Id, dpopKey, $"Refresh Token {refreshToken.Id}", boundKey);
            throw new OAuthException(OAuthErrors.InvalidGrant, "The Refresh Token is bound to a key, and the token request needs a DPoP proof of that key.");
        }

        if (grant.IsRevoked)
        {
            throw invalidToken;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (refreshToken.ConsumedAt is not null)
        {
            await RevokeReusedGrantAsync(grant, refreshToken, now, cancellationToken);
            throw invalidToken;
        }

        // Refresh Tokens are issued to expire with their Grant at the latest, but the Grant's expiry is what counts.
        if (refreshToken.IsExpired(now) || grant.IsExpired(now))
        {
            throw invalidToken;
        }

        var scopes = grant.Scopes;

        // RFC 6749, Section 6: the Client may request fewer Scopes, but never more than were approved.
        if (request.Scope is not null)
        {
            if (!ScopeList.TryParse(request.Scope, out var requested) || !requested.All(scopes.Contains))
            {
                throw new OAuthException(OAuthErrors.InvalidScope, "The scope must not exceed the Scopes approved by the User.");
            }

            scopes = requested;
        }

        var accessTokenScopes = GetScopesStillAllowed(client, scopes);

        // RFC 8707, Section 2.2: resource may narrow the resources of the Grant, never widen them.
        var audience = await resourceResolver.SelectAsync(
            client,
            accessTokenScopes,
            grant.Resources,
            request.Resources ?? [],
            cancellationToken);

        // Only Grants of a User have Refresh Tokens, so a missing User cannot occur; rejected anyway.
        if (grant.UserId is not { } userId)
        {
            throw invalidToken;
        }

        var user = await userRepository.GetUserById(userId, cancellationToken);

        if (!TokenUserGuard.CanUse(user, grant.SecurityStamp))
        {
            await tokenRepository.RevokeGrant(grant.Id, now, cancellationToken);
            logger.GrantRevokedForUser(grant.Id, userId);

            throw invalidToken;
        }

        // Multi-factor authentication was required for the Client or everyone after the Grant was issued without it. Revoked, not
        // only refused, so it stays unusable if the requirement is turned off again; the User signs in again with MFA.
        if (!AuthenticationContextClasses.Satisfies(grant.AuthenticationMethods, AuthenticationContextClasses.MultiFactor)
            && (client.RequiresMfa || await secondStepPolicy.IsRequiredForEveryoneAsync(cancellationToken)))
        {
            await tokenRepository.RevokeGrant(grant.Id, now, cancellationToken);
            logger.GrantRevokedForMissingMfa(grant.Id, client.Id);

            throw new OAuthException(OAuthErrors.InvalidGrant, "The Client requires multi-factor authentication, but the User signed in without it.");
        }

        // The old token is only consumed together with saving the new ones. Otherwise a request that fails or is
        // aborted in between would leave the Client with a spent token, and its retry would count as reuse.
        await using var transaction = await tokenRepository.BeginTransactionAsync(cancellationToken);

        // Concurrent requests with the same token: the others wait for the first one, then count as reuse.
        if (!await tokenRepository.TryConsumeRefreshToken(refreshToken.Id, now, cancellationToken))
        {
            // Ended first, or the revocation would be rolled back with it.
            await transaction.DisposeAsync();
            await RevokeReusedGrantAsync(grant, refreshToken, now, cancellationToken);
            throw invalidToken;
        }

        var applicationClaims = await ReadJwtClaimsAsync(grant, client, audience, cancellationToken);
        var tokens = tokenIssuer.Issue(
            grant,
            client,
            audience,
            now,
            applicationClaims,
            GetBinding(client, dpopKey, refreshToken.JwkThumbprint));

        await tokenRepository.AddTokens(tokens.AccessToken, tokens.RefreshToken, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.TokensRefreshed(grant.Id, client.Id, FormatAudience(audience.Audience));
        CountIssued(GrantTypeNames.RefreshToken, tokens, audience, idToken: false);

        return tokens.Response;
    }

    /// <summary>
    ///     The keys of new tokens of a User: the Access Token is bound to the key of the request's proof, if any. The
    ///     Refresh Token of a Public Client keeps the key of the one it replaces, or is bound to the proof's key (RFC
    ///     9449, Section 5); that of a Confidential Client is never bound, because the Client authenticates anyway.
    /// </summary>
    private static TokenBinding GetBinding(Client client, string? dpopKey, string? refreshTokenKey)
    {
        return new TokenBinding(
            dpopKey,
            client.Type == ClientType.Public ? refreshTokenKey ?? dpopKey : null);
    }

    /// <summary>
    ///     The <c>roles</c> and <c>groups</c> of the User for a JWT Access Token, read now, so the token carries the
    ///     assignments as they are when it is issued. Null for an opaque token, which gets them live at introspection,
    ///     and for a Grant without User.
    /// </summary>
    private async Task<ApplicationClaims?> ReadJwtClaimsAsync(
        Grant grant,
        Client client,
        TokenAudience audience,
        CancellationToken cancellationToken)
    {
        if (audience.JwtResource is not { } api || grant.UserId is null)
        {
            return null;
        }

        return await applicationClaimsReader.ReadAsync(
            grant.UserId,
            api.Id,
            ApplicationClaims.AreGroupsGranted(grant.Scopes, client),
            cancellationToken);
    }

    /// <summary>
    ///     OAuth 2.1, Section 4.3.1: a rotated Refresh Token that is used again was probably stolen, and the server
    ///     cannot tell whether the attacker or the Client used it first. So the whole Grant is revoked.
    /// </summary>
    private async Task RevokeReusedGrantAsync(
        Grant grant,
        RefreshToken refreshToken,
        DateTime now,
        CancellationToken cancellationToken)
    {
        await tokenRepository.RevokeGrant(refreshToken.GrantId, now, cancellationToken);
        logger.RefreshTokenReused(refreshToken.Id, refreshToken.GrantId);
        metrics.TokenReuseDetected(AuthoraMetrics.ReuseKinds.RefreshToken);

        await auditLog.RecordNowAsync(
            new AuditEntry(
                AuditEventTypes.OAuth.RefreshTokenReused,
                AuditTargetTypes.User,
                grant.UserId.ToString(),
                $"Refresh Token {refreshToken.Id}, Grant {grant.Id} revoked")
            {
                Outcome = AuditOutcome.Failed,
                ClientId = grant.ClientId
            },
            cancellationToken);
    }

    private async Task RecordCodeReusedAsync(
        Client client,
        AuthorizationCode authorizationCode,
        int revokedGrants,
        CancellationToken cancellationToken)
    {
        await auditLog.RecordNowAsync(
            new AuditEntry(
                AuditEventTypes.OAuth.AuthorizationCodeReused,
                AuditTargetTypes.User,
                authorizationCode.UserId.ToString(),
                $"Authorization Code {authorizationCode.Id}, {revokedGrants} Grant(s) revoked")
            {
                Outcome = AuditOutcome.Failed,
                ClientId = client.Id
            },
            cancellationToken);
    }

    /// <summary>
    ///     Whether the Consent the code was issued under still exists and contains the Scopes of the new Grant. A Consent
    ///     given again after a revocation is a new Consent and does not count, so the revocation cancels the code for good.
    /// </summary>
    private async Task<bool> HasConsentAsync(
        AuthorizationCode authorizationCode,
        IReadOnlyList<string> scopes,
        CancellationToken cancellationToken)
    {
        if (authorizationCode.ConsentId is not { } consentId)
        {
            return false;
        }

        var consent = await consentRepository.GetConsent(authorizationCode.UserId, authorizationCode.ClientId, cancellationToken);

        return consent is not null && consent.Id == consentId && consent.Covers(scopes);
    }

    /// <summary>
    ///     Removes Scopes that an administrator disallowed for the Client after the User approved them.
    /// </summary>
    private static IReadOnlyList<string> GetScopesStillAllowed(Client client, IReadOnlyList<string> scopes)
    {
        var allowed = scopes.Where(client.IsScopeAllowed).ToList();

        if (allowed.Count == 0)
        {
            throw new OAuthException(OAuthErrors.InvalidScope, "None of the approved Scopes is allowed for the Client anymore.");
        }

        return allowed;
    }
}
