// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Clients;
using Authora.Core.Application.OAuth.Authorize;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.OAuth.SignInTarget;

/// <summary>
///     The Service to find the application a User signs in to from the authorization request they came with.
/// </summary>
/// <remarks>
///     Only reads: unlike <see cref="ValidateAuthorizationRequestService"/>, it does not start the interaction of a
///     pushed authorization request and logs nothing, because the sign-in page only shows the result. It returns only
///     what an administrator configured: the Name of an enabled Client and the origin of one of its registered Redirect
///     URIs. Text from the request itself is never shown, so a crafted link cannot name another application.
/// </remarks>
/// <param name="clientRepository">An Instance of a IClientRepository to find the Client.</param>
/// <param name="clientLogoRepository">An Instance of a IClientLogoRepository to find the logo of the Client.</param>
/// <param name="pushedAuthorizationRequestRepository">An Instance of a IPushedAuthorizationRequestRepository to read a pushed request.</param>
/// <param name="secretHasher">Hashes the request_uri, which is stored as a hash.</param>
/// <param name="timeProvider">The current time.</param>
public sealed class GetSignInTargetService(
    IClientRepository clientRepository,
    IClientLogoRepository clientLogoRepository,
    IPushedAuthorizationRequestRepository pushedAuthorizationRequestRepository,
    ISecretHasher secretHasher,
    TimeProvider timeProvider)
{
    /// <summary>
    ///     Finds the application of an authorization request.
    /// </summary>
    /// <param name="request">The parameters of the authorization request.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The application, or null if the request names no enabled Client or a Redirect URI it did not register.</returns>
    public async Task<SignInTarget?> ExecuteAsync(AuthorizationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!Guid.TryParseExact(request.ClientId, "D", out var clientId))
        {
            return null;
        }

        var redirectUri = request.RedirectUri;

        // A pushed request (RFC 9126) carries its parameters in the stored request, not in the URL.
        if (request.RequestUri is not null)
        {
            var pushed = await pushedAuthorizationRequestRepository.GetPushedAuthorizationRequestByHash(
                secretHasher.Hash(request.RequestUri),
                cancellationToken);

            if (pushed is null || pushed.ClientId != clientId || pushed.ConsumedAt is not null
                || !pushed.IsUsable(timeProvider.GetUtcNow().UtcDateTime))
            {
                return null;
            }

            redirectUri = pushed.GetValues("redirect_uri") is [var stored] ? stored : null;
        }

        var client = await clientRepository.GetClientById(clientId, cancellationToken);

        if (client is null || client.Status != ClientStatus.Enabled)
        {
            return null;
        }

        // Without redirect_uri, a Client with exactly one Redirect URI uses it (RFC 6749, Section 3.1.2.3).
        if (redirectUri is null)
        {
            redirectUri = client.RedirectUris.Count == 1 ? client.RedirectUris.Single().Value : null;
        }
        else if (!client.IsRedirectUriAllowed(redirectUri))
        {
            return null;
        }

        return await DescribeAsync(client, redirectUri, cancellationToken);
    }

    /// <summary>
    ///     Describes the application of a request that was already validated, e.g. on the consent page.
    /// </summary>
    /// <param name="client">The Client.</param>
    /// <param name="redirectUri">The registered Redirect URI the User returns to, or null.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The application.</returns>
    public async Task<SignInTarget> DescribeAsync(Client client, string? redirectUri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);

        var origin = redirectUri is not null && Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri)
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;

        var logoVersion = await clientLogoRepository.GetLogoVersion(client.Id, cancellationToken);

        return new SignInTarget(
            client.Name,
            origin,
            logoVersion is null ? null : ClientLogoPath.For(client.Id, logoVersion),
            client.ClientUri,
            client.PolicyUri,
            client.TosUri);
    }
}
