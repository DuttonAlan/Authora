// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.OAuth.Dpop;
using Authora.Core.Application.OAuth.Introspect;

namespace Authora.Core.Application.Oidc.UserInfo;

/// <summary>
///     The Service behind the UserInfo endpoint (OpenID Connect Core 1.0, Section 5.3). Returns the identity
///     claims of the User an Access Token was issued for.
/// </summary>
/// <remarks>
///     The token must be active (see <see cref="AccessTokenValidator"/>), sent with the right scheme (a DPoP-bound
///     token only with a DPoP proof, see <see cref="ResourceAccessValidator"/>) and contain
///     <see cref="OidcScopes.OpenId"/>. Only the claims of the token's Scopes are returned, the same as in the ID
///     Token, see <see cref="IdentityClaims"/>. ID Tokens are not accepted, because only Access Tokens are looked up.
/// </remarks>
/// <param name="resourceAccessValidator">The validator of the Access Token and its DPoP proof.</param>
/// <param name="userRepository">An Instance of a IUserRepository to load the User.</param>
public sealed class GetUserInfoService(ResourceAccessValidator resourceAccessValidator, IUserRepository userRepository)
{
    /// <summary>
    ///     Returns the claims of the User of an Access Token.
    /// </summary>
    /// <param name="request">The Access Token, its scheme and the DPoP proofs of the request.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The claims by name.</returns>
    /// <exception cref="OAuthException">
    ///     Thrown with <see cref="OAuthErrors.InvalidToken"/> when the token is not active or has no User, with
    ///     <see cref="OAuthErrors.InvalidDpopProof"/> or <see cref="OAuthErrors.UseDpopNonce"/> when its DPoP proof is
    ///     invalid, or with <see cref="OAuthErrors.InsufficientScope"/> when it lacks <see cref="OidcScopes.OpenId"/>.
    /// </exception>
    public async Task<IReadOnlyDictionary<string, object>> ExecuteAsync(
        ResourceAccessRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var token = await resourceAccessValidator.ValidateAsync(request, cancellationToken);

        // A token a Client obtained for itself (client_credentials) has no User to describe.
        if (token.UserId is not { } userId)
        {
            throw new OAuthException(OAuthErrors.InvalidToken, "The Access Token belongs to no User.");
        }

        // RFC 8707: a token requested only for other APIs must not be usable at Authora.
        if (!token.IsMeantForAuthora)
        {
            throw new OAuthException(OAuthErrors.InvalidToken, "The Access Token is not meant for Authora.");
        }

        if (!token.Scopes.Contains(OidcScopes.OpenId))
        {
            throw new OAuthException(OAuthErrors.InsufficientScope, $"The Access Token must have the Scope {OidcScopes.OpenId}.");
        }

        // The validator checked the User, so this only fails if the User was deleted in the meantime.
        var user = await userRepository.GetUserById(userId, cancellationToken)
            ?? throw new OAuthException(OAuthErrors.InvalidToken, "The Access Token is invalid, expired or revoked.");

        return IdentityClaims.Get(user, token.Scopes);
    }
}
