// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Abstractions;
using Authora.Core.Application.OAuth.Resources;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.OAuth.Authorize;

/// <summary>
///     The Service to validate a request to the /authorize endpoint.
/// </summary>
/// <remarks>
///     The Client and the Redirect URI are validated first. Until both are valid, errors are only shown to the User.
///     After that, errors are sent to the Redirect URI. The request is validated again when the User submits the
///     consent form, because the form fields come from the browser.
///     A request with a <c>request_uri</c> Authora issued is loaded from the pushed authorization request (RFC 9126)
///     instead, and all other parameters except <c>client_id</c> are ignored. Its stored parameters are validated
///     again on every use, because the Client may have changed since they were pushed.
/// </remarks>
/// <param name="clientRepository">An Instance of a IClientRepository to load the Client.</param>
/// <param name="pushedAuthorizationRequestRepository">An Instance of a IPushedAuthorizationRequestRepository to load pushed requests.</param>
/// <param name="resourceResolver">Resolves and checks the <c>resource</c> parameter.</param>
/// <param name="secretHasher">The hasher for the <c>request_uri</c>.</param>
/// <param name="timeProvider">The TimeProvider to check the expiry of pushed requests.</param>
/// <param name="options">The OAuth settings, whether pushed authorization requests are required.</param>
/// <param name="logger">The Logger to record rejected requests.</param>
public sealed class ValidateAuthorizationRequestService(
    IClientRepository clientRepository,
    IPushedAuthorizationRequestRepository pushedAuthorizationRequestRepository,
    ResourceResolver resourceResolver,
    ISecretHasher secretHasher,
    TimeProvider timeProvider,
    IOptions<OAuthOptions> options,
    ILogger<ValidateAuthorizationRequestService> logger)
{
    /// <summary>
    ///     The description of every rejected <c>request_uri</c>, so it does not tell whether the reference exists.
    /// </summary>
    private const string InvalidRequestUriDescription = "The request_uri is unknown, expired, already used or belongs to another Client.";

    /// <summary>
    ///     The only supported <c>response_type</c>.
    /// </summary>
    public const string ResponseTypeCode = "code";

    /// <summary>
    ///     The only supported <c>response_mode</c>.
    /// </summary>
    public const string ResponseModeQuery = "query";

    /// <summary>
    ///     Validates a request to the /authorize endpoint, or loads and validates the pushed request it refers to.
    /// </summary>
    /// <param name="request">The parameters of the request.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The valid request, or the error and whether it may be redirected to the Client.</returns>
    public async Task<AuthorizationRequestValidationResult> ExecuteAsync(
        AuthorizationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = request.IsPushedReference
            ? await LoadPushedAsync(request, cancellationToken)
            : await ValidateAsync(request, pushed: false, cancellationToken);

        if (!result.IsValid)
        {
            logger.AuthorizationRequestRejected(request.ClientId ?? "(none)", result.Error);
        }

        return result;
    }

    /// <summary>
    ///     Validates the parameters of a request a Client pushes to the pushed authorization request endpoint (RFC
    ///     9126), exactly like a request to the /authorize endpoint, except that pushing is never required.
    /// </summary>
    /// <param name="request">The parameters of the request, without <c>request_uri</c>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The valid request, or the error, which is returned to the Client directly.</returns>
    public async Task<AuthorizationRequestValidationResult> ValidatePushedAsync(
        AuthorizationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await ValidateAsync(request, pushed: true, cancellationToken);

        if (!result.IsValid)
        {
            logger.PushedAuthorizationRequestRejected(request.ClientId ?? "(none)", result.Error);
        }

        return result;
    }

    /// <summary>
    ///     Loads the pushed request a <c>request_uri</c> refers to and validates its parameters. Until the reference is
    ///     known to belong to the Client, the Redirect URI is not trusted, so errors are only shown to the User.
    /// </summary>
    private async Task<AuthorizationRequestValidationResult> LoadPushedAsync(
        AuthorizationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DuplicateParameters.Contains("client_id") || request.DuplicateParameters.Contains(AuthorizationRequest.RequestUriParameter))
        {
            return AuthorizationRequestValidationResult.NotRedirectable(
                OAuthErrors.InvalidRequest,
                "The client_id and request_uri parameters must not be sent more than once.");
        }

        // RFC 9126, Section 4: client_id is required, so the reference cannot be used by another Client.
        if (request.ClientId is null)
        {
            return AuthorizationRequestValidationResult.NotRedirectable(
                OAuthErrors.InvalidRequest,
                "The client_id parameter is required with a request_uri.");
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var pushedRequest = await pushedAuthorizationRequestRepository.GetPushedAuthorizationRequestByHash(
            secretHasher.Hash(request.RequestUri!),
            cancellationToken);

        string? reason = null;

        if (pushedRequest is null)
        {
            reason = "is unknown";
        }
        else if (!Guid.TryParseExact(request.ClientId, "D", out var clientId) || clientId != pushedRequest.ClientId)
        {
            reason = $"belongs to Client {pushedRequest.ClientId}";
        }
        else if (pushedRequest.ConsumedAt is not null)
        {
            reason = "was already used";
        }
        else if (!pushedRequest.IsUsable(now))
        {
            reason = "has expired";
        }

        if (pushedRequest is null || reason is not null)
        {
            logger.RequestUriRejected(request.ClientId, reason!);

            return AuthorizationRequestValidationResult.NotRedirectable(OAuthErrors.InvalidRequestUri, InvalidRequestUriDescription);
        }

        // The first use starts the interaction with the User, which may take longer than the reference may wait.
        var interactionStartedAt = pushedRequest.InteractionStartedAt ?? now;

        if (pushedRequest.InteractionStartedAt is null)
        {
            await pushedAuthorizationRequestRepository.StartInteraction(
                pushedRequest.Id,
                now,
                now + PushedAuthorizationRequest.InteractionLifetime,
                cancellationToken);
        }

        var stored = AuthorizationRequest.FromParameters(pushedRequest.GetValues);
        var result = await ValidateAsync(stored, pushed: true, cancellationToken);

        return result.FromPushedRequest(pushedRequest, interactionStartedAt);
    }

    private async Task<AuthorizationRequestValidationResult> ValidateAsync(
        AuthorizationRequest request,
        bool pushed,
        CancellationToken cancellationToken)
    {
        if (request.DuplicateParameters.Contains("client_id") || request.DuplicateParameters.Contains("redirect_uri"))
        {
            return AuthorizationRequestValidationResult.NotRedirectable(
                OAuthErrors.InvalidRequest,
                "The client_id and redirect_uri parameters must not be sent more than once.");
        }

        if (!Guid.TryParseExact(request.ClientId, "D", out var clientId))
        {
            return AuthorizationRequestValidationResult.NotRedirectable(
                OAuthErrors.InvalidRequest,
                "The client_id parameter is missing or malformed.");
        }

        var client = await clientRepository.GetClientById(clientId, cancellationToken);

        if (client is null)
        {
            return AuthorizationRequestValidationResult.NotRedirectable(
                OAuthErrors.InvalidRequest,
                "The Client is unknown.");
        }

        string redirectUri;

        if (request.RedirectUri is null)
        {
            // OAuth 2.1, Section 4.1.1: redirect_uri may only be omitted if exactly one Redirect URI is registered.
            if (client.RedirectUris.Count != 1)
            {
                return AuthorizationRequestValidationResult.NotRedirectable(
                    OAuthErrors.InvalidRequest,
                    "The redirect_uri parameter is required.");
            }

            redirectUri = client.RedirectUris.Single().Value;
        }
        else if (client.IsRedirectUriAllowed(request.RedirectUri))
        {
            redirectUri = request.RedirectUri;
        }
        else
        {
            return AuthorizationRequestValidationResult.NotRedirectable(
                OAuthErrors.InvalidRequest,
                "The redirect_uri is not registered for the Client.");
        }

        if (client.Status == ClientStatus.Disabled)
        {
            return AuthorizationRequestValidationResult.NotRedirectable(
                OAuthErrors.UnauthorizedClient,
                "The Client is disabled.");
        }

        // From here on, the Client and the Redirect URI are valid, so errors are sent to the Client.
        var state = request.DuplicateParameters.Contains("state") ? null : request.State;

        AuthorizationRequestValidationResult Fail(string error, string description)
        {
            return AuthorizationRequestValidationResult.Redirectable(error, description, redirectUri, state);
        }

        // RFC 9126, Section 5: the parameters in the URL may have been changed in the browser.
        if (!pushed && (options.Value.RequirePushedAuthorizationRequests || client.RequiresPushedAuthorizationRequests))
        {
            return Fail(
                OAuthErrors.InvalidRequest,
                "The Client must push the authorization request to the pushed authorization request endpoint and send its request_uri.");
        }

        if (request.DuplicateParameters.Count > 0)
        {
            return Fail(
                OAuthErrors.InvalidRequest,
                $"The parameter {request.DuplicateParameters.First()} must not be sent more than once.");
        }

        if (request.UnsupportedParameter is not null)
        {
            return Fail(
                request.UnsupportedParameter switch
                {
                    "request" => OAuthErrors.RequestNotSupported,
                    "request_uri" => OAuthErrors.RequestUriNotSupported,
                    _ => OAuthErrors.RegistrationNotSupported
                },
                $"The {request.UnsupportedParameter} parameter is not supported.");
        }

        if (request.ResponseType is null)
        {
            return Fail(OAuthErrors.InvalidRequest, "The response_type parameter is required.");
        }

        if (request.ResponseType != ResponseTypeCode)
        {
            return Fail(OAuthErrors.UnsupportedResponseType, "Only the response_type code is supported.");
        }

        if (request.ResponseMode is not null && request.ResponseMode != ResponseModeQuery)
        {
            return Fail(OAuthErrors.InvalidRequest, "Only the response_mode query is supported.");
        }

        if (!client.IsGrantTypeAllowed(GrantTypes.AuthorizationCode))
        {
            return Fail(OAuthErrors.UnauthorizedClient, "The Client is not allowed to use the Authorization Code Grant.");
        }

        if (request.CodeChallenge is null)
        {
            if (client.RequiresPkce)
            {
                return Fail(OAuthErrors.InvalidRequest, "PKCE is required: the code_challenge parameter is missing.");
            }

            if (request.CodeChallengeMethod is not null)
            {
                return Fail(OAuthErrors.InvalidRequest, "The code_challenge_method was sent without a code_challenge.");
            }
        }
        else
        {
            // A sent code_challenge is checked even if the Client may omit PKCE. Without a method, RFC 7636 defaults to
            // plain, which is not allowed.
            if (request.CodeChallengeMethod != Pkce.MethodS256)
            {
                return Fail(OAuthErrors.InvalidRequest, "The code_challenge_method must be S256.");
            }

            if (!Pkce.IsValidCodeChallenge(request.CodeChallenge))
            {
                return Fail(OAuthErrors.InvalidRequest, "The code_challenge must be a Base64Url encoded SHA-256 hash.");
            }
        }

        if (!ScopeList.TryParse(request.Scope, out var scopeNames))
        {
            return Fail(OAuthErrors.InvalidScope, $"The scope parameter is missing, contains an invalid Scope or is longer than {ScopeList.MaxLength} characters.");
        }

        var notAllowed = scopeNames.FirstOrDefault(name => !client.IsScopeAllowed(name));

        if (notAllowed is not null)
        {
            return Fail(OAuthErrors.InvalidScope, $"The Scope {notAllowed} is not allowed for the Client.");
        }

        var scopes = scopeNames
            .Select(name => client.AllowedScopes.First(scope => string.Equals(scope.Name, name, StringComparison.Ordinal)))
            .ToList();

        if (request.Nonce?.Length > AuthorizationCode.NonceMaxLength)
        {
            return Fail(OAuthErrors.InvalidRequest, $"The nonce must be at most {AuthorizationCode.NonceMaxLength} characters long.");
        }

        if (request.DpopJkt is not null && !JwkThumbprint.IsValid(request.DpopJkt))
        {
            return Fail(OAuthErrors.InvalidRequest, "The dpop_jkt must be a SHA-256 JWK Thumbprint: 43 Base64Url characters.");
        }

        var promptValues = (request.Prompt ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (promptValues.Contains(PromptValues.None) && promptValues.Distinct(StringComparer.Ordinal).Count() > 1)
        {
            return Fail(OAuthErrors.InvalidRequest, "The prompt value none must not be combined with other values.");
        }

        // Unknown values are ignored, e.g. "create" of OpenID Connect Prompt Create 1.0.
        var prompts = promptValues.Where(PromptValues.All.Contains).ToHashSet(StringComparer.Ordinal);

        TimeSpan? maxAge = null;

        if (request.MaxAge is not null)
        {
            if (!int.TryParse(request.MaxAge, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            {
                return Fail(OAuthErrors.InvalidRequest, "The max_age must be a non-negative number of seconds.");
            }

            maxAge = TimeSpan.FromSeconds(seconds);
        }

        // OpenID Connect Core 1.0, Section 3.1.2.1: acr_values is a voluntary request, so values Authora does not
        // know are ignored instead of rejected, e.g. "1 2" of older test suites.
        var acrValues = (request.AcrValues ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(value => AuthenticationContextClasses.Rank(value) >= 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        IReadOnlyList<Guid> resources = [];

        if (request.Resources.Count > 0)
        {
            try
            {
                resources = await resourceResolver.ValidateAuthorizationResourcesAsync(client, scopes, request.Resources, cancellationToken);
            }
            catch (OAuthException exception)
            {
                return Fail(exception.Error, exception.Message);
            }
        }

        return AuthorizationRequestValidationResult.Valid(new ValidatedAuthorizationRequest(
            client,
            redirectUri,
            request.RedirectUri,
            scopes,
            state,
            request.CodeChallenge,
            request.Nonce,
            prompts,
            maxAge,
            acrValues,
            resources)
        {
            DpopJkt = request.DpopJkt
        });
    }
}
