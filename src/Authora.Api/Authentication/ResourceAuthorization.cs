// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.OAuth.Dpop;

using Microsoft.Net.Http.Headers;

namespace Authora.Api.Authentication;

/// <summary>
///     Reads the Access Token of a request to a resource of Authora (UserInfo, admin API) from the Authorization header,
///     sent as <c>Bearer</c> (RFC 6750) or <c>DPoP</c> with a proof (RFC 9449, Section 7), and writes the
///     <c>WWW-Authenticate</c> challenges.
/// </summary>
internal static class ResourceAuthorization
{
    /// <summary>
    ///     The scheme of Bearer tokens (RFC 6750).
    /// </summary>
    public const string BearerScheme = "Bearer";

    /// <summary>
    ///     The scheme of DPoP-bound tokens, and the name of the header with the proof (RFC 9449).
    /// </summary>
    public const string DpopScheme = "DPoP";

    /// <summary>
    ///     The header with a server nonce (RFC 9449, Section 8).
    /// </summary>
    public const string DpopNonceHeader = "DPoP-Nonce";

    /// <summary>
    ///     The challenge of the DPoP scheme without an error, naming the accepted algorithms (RFC 9449, Section 7.1).
    /// </summary>
    public static readonly string DpopChallenge = $"{DpopScheme} algs=\"{string.Join(' ', DpopAlgorithms.All)}\"";

    /// <summary>
    ///     Reads the token, its scheme and the DPoP proofs of a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The token and the proofs, or null if the request has no Authorization header of either scheme.</returns>
    public static ResourceAccessRequest? Read(HttpRequest request)
    {
        string? authorization = request.Headers.Authorization;

        if (authorization is null)
        {
            return null;
        }

        bool isDpop;

        if (authorization.StartsWith(BearerScheme + " ", StringComparison.OrdinalIgnoreCase))
        {
            isDpop = false;
        }
        else if (authorization.StartsWith(DpopScheme + " ", StringComparison.OrdinalIgnoreCase))
        {
            isDpop = true;
        }
        else
        {
            return null;
        }

        var token = authorization[((isDpop ? DpopScheme : BearerScheme).Length + 1)..].Trim();

        return new ResourceAccessRequest(
            isDpop,
            token,
            ReadDpopProofs(request),
            request.Method,
            request.Path.HasValue ? request.Path.Value : "/");
    }

    /// <summary>
    ///     The values of the <c>DPoP</c> header, one per header sent.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The proofs; empty if the header was not sent.</returns>
    public static IReadOnlyList<string> ReadDpopProofs(HttpRequest request)
    {
        return request.Headers[DpopScheme].Select(value => value ?? string.Empty).ToList();
    }

    /// <summary>
    ///     Adds the challenges for a request without a token: both schemes are accepted.
    /// </summary>
    /// <param name="response">The response.</param>
    public static void AppendChallenges(HttpResponse response)
    {
        response.Headers.Append(HeaderNames.WWWAuthenticate, BearerScheme);
        response.Headers.Append(HeaderNames.WWWAuthenticate, DpopChallenge);
    }

    /// <summary>
    ///     Adds the challenge for a rejected token or proof: under the DPoP scheme for errors of the proof and for
    ///     tokens sent with that scheme, under the Bearer scheme otherwise. With <see cref="OAuthErrors.UseDpopNonce"/>,
    ///     the <c>DPoP-Nonce</c> header carries a new nonce.
    /// </summary>
    /// <param name="context">The HttpContext of the request.</param>
    /// <param name="isDpop">Whether the token was sent with the DPoP scheme.</param>
    /// <param name="error">The error code, see <see cref="OAuthErrors"/>.</param>
    /// <param name="description">The description, or null to send none.</param>
    /// <param name="parameters">Further parameters of the challenge, e.g. <c>scope="openid"</c>, or null.</param>
    public static void AppendErrorChallenge(HttpContext context, bool isDpop, string error, string? description, string? parameters = null)
    {
        var dpop = isDpop || error is OAuthErrors.InvalidDpopProof or OAuthErrors.UseDpopNonce;

        var challenge = $"{(dpop ? DpopScheme : BearerScheme)} error=\"{error}\"";

        if (description is not null)
        {
            challenge += $", error_description=\"{description}\"";
        }

        if (parameters is not null)
        {
            challenge += $", {parameters}";
        }

        if (dpop)
        {
            challenge += $", algs=\"{string.Join(' ', DpopAlgorithms.All)}\"";
        }

        context.Response.Headers.Append(HeaderNames.WWWAuthenticate, challenge);

        if (error == OAuthErrors.UseDpopNonce)
        {
            AppendNonce(context);
        }
    }

    /// <summary>
    ///     Adds the current server nonce in the <c>DPoP-Nonce</c> header.
    /// </summary>
    /// <param name="context">The HttpContext of the request.</param>
    public static void AppendNonce(HttpContext context)
    {
        var nonceIssuer = context.RequestServices.GetRequiredService<IDpopNonceIssuer>();
        var timeProvider = context.RequestServices.GetRequiredService<TimeProvider>();

        context.Response.Headers[DpopNonceHeader] = nonceIssuer.GetCurrent(timeProvider.GetUtcNow().UtcDateTime);
    }
}
