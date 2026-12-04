// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.OAuth.Introspect;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.OAuth.Dpop;

/// <summary>
///     Validates the Access Token of a request to a resource of Authora itself (UserInfo, admin API), sent as
///     <c>Authorization: Bearer</c> (RFC 6750) or <c>Authorization: DPoP</c> with a proof (RFC 9449, Section 7).
/// </summary>
/// <remarks>
///     A Bearer token is accepted as a Bearer token. A DPoP-bound token is only accepted with the <c>DPoP</c> scheme
///     and a proof signed by its key (<c>cnf.jkt</c>) whose <c>ath</c> hashes it, so a stolen bound token is useless.
///     The <c>DPoP</c> scheme with an unbound token is rejected, so a Client cannot mistake one for the other.
/// </remarks>
/// <param name="accessTokenValidator">Checks that the token is active.</param>
/// <param name="dpopProofValidator">Checks the DPoP proof.</param>
/// <param name="logger">The Logger to record rejected bound tokens.</param>
public sealed class ResourceAccessValidator(
    AccessTokenValidator accessTokenValidator,
    DpopProofValidator dpopProofValidator,
    ILogger<ResourceAccessValidator> logger)
{
    /// <summary>
    ///     Validates the Access Token of a request.
    /// </summary>
    /// <param name="request">The token, its scheme and the DPoP proofs of the request.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The active token.</returns>
    /// <exception cref="OAuthException">
    ///     Thrown with <see cref="OAuthErrors.InvalidToken"/> when the token is not active or was sent with the wrong
    ///     scheme or key, and with <see cref="OAuthErrors.InvalidDpopProof"/> or <see cref="OAuthErrors.UseDpopNonce"/>
    ///     when the proof is missing or invalid.
    /// </exception>
    public async Task<ValidatedAccessToken> ValidateAsync(ResourceAccessRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrEmpty(request.AccessToken))
        {
            throw new OAuthException(OAuthErrors.InvalidToken, "The Access Token is missing.");
        }

        var token = await accessTokenValidator.ValidateAsync(request.AccessToken, cancellationToken)
            ?? throw new OAuthException(OAuthErrors.InvalidToken, "The Access Token is invalid, expired or revoked.");

        if (!request.IsDpop)
        {
            // RFC 9449, Section 7.2: a bound token sent as Bearer token is rejected, or the binding would protect nothing.
            if (token.JwkThumbprint is not null)
            {
                logger.BoundAccessTokenRejected(token.Id, token.ClientId, "it is DPoP-bound, but was sent as a Bearer token");

                throw new OAuthException(OAuthErrors.InvalidToken, "The Access Token is DPoP-bound and must be sent with the DPoP scheme and a proof.");
            }

            return token;
        }

        var jwkThumbprint = await dpopProofValidator.ValidateAsync(
            request.DpopProofs,
            request.Method,
            request.Path,
            request.AccessToken,
            token.ClientId,
            cancellationToken)
            ?? throw new OAuthException(OAuthErrors.InvalidDpopProof, "The DPoP scheme requires a DPoP proof.");

        if (token.JwkThumbprint is null)
        {
            logger.BoundAccessTokenRejected(token.Id, token.ClientId, "it is a Bearer token, but was sent with the DPoP scheme");

            throw new OAuthException(OAuthErrors.InvalidToken, "The Access Token is not DPoP-bound and must be sent with the Bearer scheme.");
        }

        if (!string.Equals(jwkThumbprint, token.JwkThumbprint, StringComparison.Ordinal))
        {
            logger.DpopKeyMismatch(token.ClientId, jwkThumbprint, $"Access Token {token.Id}", token.JwkThumbprint);

            throw new OAuthException(OAuthErrors.InvalidToken, "The Access Token is bound to another key than the DPoP proof.");
        }

        return token;
    }
}

/// <summary>
///     A request to a resource of Authora with an Access Token.
/// </summary>
/// <param name="IsDpop">Whether the token was sent with the <c>DPoP</c> scheme instead of <c>Bearer</c>.</param>
/// <param name="AccessToken">The Access Token from the Authorization header.</param>
/// <param name="DpopProofs">The values of the <c>DPoP</c> header; empty if it was not sent.</param>
/// <param name="Method">The HTTP method of the request, for <c>htm</c>.</param>
/// <param name="Path">The path of the request below the Issuer, for <c>htu</c>.</param>
public sealed record ResourceAccessRequest(
    bool IsDpop,
    string AccessToken,
    IReadOnlyList<string> DpopProofs,
    string Method,
    string Path)
{
    /// <summary>
    ///     Returns a description without the token and proofs, so they are not written to logs by accident.
    /// </summary>
    /// <returns>A description of the request.</returns>
    public override string ToString() => $"ResourceAccessRequest({(IsDpop ? "DPoP" : "Bearer")}, {Method} {Path})";
}
