// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.OAuth.Authorize;
using Authora.Core.Application.OAuth.ClientAuthentication;
using Authora.Core.Application.OAuth.Dpop;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.OAuth.PushedAuthorization.Push;

/// <summary>
///     The Service of the pushed authorization request endpoint (RFC 9126): authenticates the Client, validates the
///     authorization request like the /authorize endpoint does, and stores it under a new, short-lived
///     <c>request_uri</c>.
/// </summary>
/// <remarks>
///     Only the parameters of an authorization request are stored (<see cref="AuthorizationRequest.ParameterNames"/>),
///     never the credentials of the Client, and the <c>request_uri</c> only as a hash.
/// </remarks>
/// <param name="clientAuthenticator">Authenticates the Client like at the token endpoint.</param>
/// <param name="dpopProofValidator">Checks a DPoP proof sent with the request, whose key the code is bound to.</param>
/// <param name="validateAuthorizationRequestService">The Service to validate the parameters.</param>
/// <param name="pushedAuthorizationRequestRepository">An Instance of a IPushedAuthorizationRequestRepository to store the request.</param>
/// <param name="secretGenerator">The generator for the random part of the <c>request_uri</c>.</param>
/// <param name="secretHasher">The hasher for the stored <c>request_uri</c>.</param>
/// <param name="timeProvider">The TimeProvider for the creation time and expiry.</param>
/// <param name="options">The OAuth settings with the lifetime of the reference.</param>
/// <param name="logger">The Logger to record stored and rejected requests.</param>
public sealed class PushAuthorizationRequestService(
    ClientAuthenticator clientAuthenticator,
    DpopProofValidator dpopProofValidator,
    ValidateAuthorizationRequestService validateAuthorizationRequestService,
    IPushedAuthorizationRequestRepository pushedAuthorizationRequestRepository,
    ISecretGenerator secretGenerator,
    ISecretHasher secretHasher,
    TimeProvider timeProvider,
    IOptions<OAuthOptions> options,
    ILogger<PushAuthorizationRequestService> logger)
{
    /// <summary>
    ///     Validates and stores a pushed authorization request.
    /// </summary>
    /// <param name="credentials">The credentials the Client sent.</param>
    /// <param name="request">The parameters of the authorization request, including <c>request_uri</c> if sent.</param>
    /// <param name="dpopProofs">
    ///     The values of the <c>DPoP</c> header; empty if it was not sent. With a proof, the Authorization Code is
    ///     bound to its key, as if <c>dpop_jkt</c> had been sent (RFC 9449, Section 10.1).
    /// </param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The <c>request_uri</c> and its lifetime.</returns>
    /// <exception cref="OAuthException">
    ///     Thrown with <see cref="OAuthErrors.InvalidClient"/> when the Client authentication fails, and with the error
    ///     of the validation when the request is invalid.
    /// </exception>
    public async Task<PushedAuthorizationResponse> ExecuteAsync(
        ClientCredentials credentials,
        AuthorizationRequest request,
        IReadOnlyList<string> dpopProofs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(dpopProofs);

        var client = await clientAuthenticator.AuthenticateAsync(credentials, cancellationToken);

        // A Client authenticated with the Authorization header may omit client_id in the body.
        request = request with { ClientId = client.Id.ToString() };

        // RFC 9126, Section 2.1: a request_uri cannot be pushed itself.
        if (request.RequestUri is not null || request.DuplicateParameters.Contains(AuthorizationRequest.RequestUriParameter))
        {
            throw Reject(client, OAuthErrors.InvalidRequest, "The request_uri parameter must not be pushed.");
        }

        var dpopKey = await dpopProofValidator.ValidateAsync(
            dpopProofs,
            DpopProofValidator.PostMethod,
            DpopProofValidator.PushedAuthorizationRequestEndpointPath,
            accessToken: null,
            client.Id,
            cancellationToken);

        if (dpopKey is not null && !request.DuplicateParameters.Contains(AuthorizationRequest.DpopJktParameter))
        {
            // RFC 9449, Section 10.1: both name the key the code is bound to, so they must agree.
            if (request.DpopJkt is not null && !string.Equals(request.DpopJkt, dpopKey, StringComparison.Ordinal))
            {
                throw Reject(client, OAuthErrors.InvalidDpopProof, "The dpop_jkt does not match the key of the DPoP proof.");
            }

            request = request with { DpopJkt = dpopKey };
        }

        var parameters = request.ToParameters();

        if (PushedAuthorizationRequest.CountParameterLength(parameters) > PushedAuthorizationRequest.MaxParametersLength)
        {
            throw Reject(
                client,
                OAuthErrors.InvalidRequest,
                $"The parameters must have at most {PushedAuthorizationRequest.MaxParametersLength} characters together.");
        }

        var result = await validateAuthorizationRequestService.ValidatePushedAsync(request, cancellationToken);

        if (!result.IsValid)
        {
            throw new OAuthException(result.Error, result.ErrorDescription);
        }

        var lifetime = options.Value.PushedAuthorizationRequestLifetime;
        var requestUri = PushedAuthorizationRequest.RequestUriPrefix + secretGenerator.Generate();

        var pushedRequest = PushedAuthorizationRequest.Create(
            secretHasher.Hash(requestUri),
            client,
            parameters,
            timeProvider.GetUtcNow().UtcDateTime,
            lifetime);

        await pushedAuthorizationRequestRepository.CreatePushedAuthorizationRequest(pushedRequest, cancellationToken);

        logger.PushedAuthorizationRequestStored(pushedRequest.Id, client.Id, pushedRequest.ExpiresAt);

        return new PushedAuthorizationResponse(requestUri, (int)lifetime.TotalSeconds);
    }

    private OAuthException Reject(Client client, string error, string description)
    {
        logger.PushedAuthorizationRequestRejected(client.Id.ToString(), error);

        return new OAuthException(error, description);
    }
}
