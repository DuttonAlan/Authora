// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Core.Application.OAuth.Authorize;

/// <summary>
///     The Service to read the languages an authorization request asks the pages to be shown in (<c>ui_locales</c>).
/// </summary>
/// <remarks>
///     Only reads, like <see cref="SignInTarget.GetSignInTargetService"/>: the language of a page is no security
///     decision, so the request is not validated, but a pushed request is only read while it can still be used.
/// </remarks>
/// <param name="pushedAuthorizationRequestRepository">An Instance of a IPushedAuthorizationRequestRepository to read a pushed request.</param>
/// <param name="secretHasher">Hashes the request_uri, which is stored as a hash.</param>
/// <param name="timeProvider">The current time.</param>
public sealed class GetUiLocalesService(
    IPushedAuthorizationRequestRepository pushedAuthorizationRequestRepository,
    ISecretHasher secretHasher,
    TimeProvider timeProvider)
{
    /// <summary>
    ///     Reads the <c>ui_locales</c> of an authorization request.
    /// </summary>
    /// <param name="request">The parameters of the authorization request.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The languages in order of preference; empty if the request names none.</returns>
    public async Task<IReadOnlyList<string>> ExecuteAsync(AuthorizationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var uiLocales = request.UiLocales;

        // A pushed request (RFC 9126) carries its parameters in the stored request, not in the URL.
        if (request.IsPushedReference)
        {
            if (!Guid.TryParseExact(request.ClientId, "D", out var clientId))
            {
                return [];
            }

            var pushed = await pushedAuthorizationRequestRepository.GetPushedAuthorizationRequestByHash(
                secretHasher.Hash(request.RequestUri!),
                cancellationToken);

            if (pushed is null || pushed.ClientId != clientId || pushed.ConsumedAt is not null
                || !pushed.IsUsable(timeProvider.GetUtcNow().UtcDateTime))
            {
                return [];
            }

            uiLocales = pushed.GetValues(AuthorizationRequest.UiLocalesParameter) is [var stored] ? stored : null;
        }

        return uiLocales?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
    }
}
