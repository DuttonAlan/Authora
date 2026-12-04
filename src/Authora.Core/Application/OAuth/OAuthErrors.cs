// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.OAuth;

/// <summary>
///     The <c>error</c> codes of OAuth error responses (RFC 6749, Sections 4.1.2.1 and 5.2, RFC 7009, Section 2.2.1,
///     RFC 6750, Section 3.1, RFC 8707, Section 2, and OpenID Connect Core 1.0, Section 3.1.2.6).
/// </summary>
public static class OAuthErrors
{
    /// <summary>
    ///     The request is missing a required parameter, includes an invalid value or a parameter more than once.
    /// </summary>
    public const string InvalidRequest = "invalid_request";

    /// <summary>
    ///     Client authentication failed, e.g. an unknown Client, a wrong Secret or a disabled Client.
    /// </summary>
    public const string InvalidClient = "invalid_client";

    /// <summary>
    ///     The Authorization Code or Refresh Token is invalid, expired, revoked, already used, or was issued to
    ///     another Client, or the PKCE verification failed.
    /// </summary>
    public const string InvalidGrant = "invalid_grant";

    /// <summary>
    ///     The Client is not allowed to use this Grant Type or response type.
    /// </summary>
    public const string UnauthorizedClient = "unauthorized_client";

    /// <summary>
    ///     The Grant Type is not supported by Authora.
    /// </summary>
    public const string UnsupportedGrantType = "unsupported_grant_type";

    /// <summary>
    ///     The response type is not supported by Authora.
    /// </summary>
    public const string UnsupportedResponseType = "unsupported_response_type";

    /// <summary>
    ///     The requested Scope is invalid, unknown, or not allowed for the Client.
    /// </summary>
    public const string InvalidScope = "invalid_scope";

    /// <summary>
    ///     A <c>resource</c> parameter names no enabled API, is not approved for the Grant, or serves none of the
    ///     requested Scopes, or a requested Scope is served by none of the named resources (RFC 8707, Section 2).
    /// </summary>
    public const string InvalidTarget = "invalid_target";

    /// <summary>
    ///     The User denied the request.
    /// </summary>
    public const string AccessDenied = "access_denied";

    /// <summary>
    ///     <c>prompt=none</c> was sent, but the User is not signed in or must sign in again (OpenID Connect).
    /// </summary>
    public const string LoginRequired = "login_required";

    /// <summary>
    ///     <c>prompt=none</c> was sent, but the User must consent first (OpenID Connect): the Client is third-party
    ///     and the User's Consent does not contain every requested Scope.
    /// </summary>
    public const string ConsentRequired = "consent_required";

    /// <summary>
    ///     <c>prompt=none</c> was sent, but the User must do something else first (OpenID Connect): complete another
    ///     factor or set one up, because the Client requires multi-factor authentication or asked for it with
    ///     <c>acr_values</c>.
    /// </summary>
    public const string InteractionRequired = "interaction_required";

    /// <summary>
    ///     The <c>request</c> parameter (Request Object) is not supported (OpenID Connect).
    /// </summary>
    public const string RequestNotSupported = "request_not_supported";

    /// <summary>
    ///     The <c>request_uri</c> parameter is not supported (OpenID Connect).
    /// </summary>
    public const string RequestUriNotSupported = "request_uri_not_supported";

    /// <summary>
    ///     The <c>request_uri</c> of a pushed authorization request is unknown, expired, already used or belongs to
    ///     another Client (OpenID Connect, RFC 9126).
    /// </summary>
    public const string InvalidRequestUri = "invalid_request_uri";

    /// <summary>
    ///     The <c>registration</c> parameter is not supported (OpenID Connect).
    /// </summary>
    public const string RegistrationNotSupported = "registration_not_supported";

    /// <summary>
    ///     The Access Token sent to a protected resource is unknown, expired or revoked (RFC 6750).
    /// </summary>
    public const string InvalidToken = "invalid_token";

    /// <summary>
    ///     The Access Token sent to a protected resource lacks a required Scope (RFC 6750).
    /// </summary>
    public const string InsufficientScope = "insufficient_scope";

    /// <summary>
    ///     The DPoP proof is missing although required, malformed, wrongly signed, does not fit the request, is too
    ///     old or was used before (RFC 9449, Sections 5 and 7.1).
    /// </summary>
    public const string InvalidDpopProof = "invalid_dpop_proof";

    /// <summary>
    ///     The DPoP proof lacks a valid server nonce. The response carries a new one in the <c>DPoP-Nonce</c> header,
    ///     with which the Client sends the request again (RFC 9449, Section 8).
    /// </summary>
    public const string UseDpopNonce = "use_dpop_nonce";
}
