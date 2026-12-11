// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.OAuth.Authorize;

/// <summary>
///     The parameters of a request to the /authorize endpoint (RFC 6749, Section 4.1.1, RFC 7636, and OpenID Connect
///     Core 1.0, Section 3.1.2.1). Parameters sent without a value are treated as omitted. Unknown parameters are
///     ignored, e.g. <c>display</c> or <c>login_hint</c>.
/// </summary>
/// <param name="ClientId">The <c>client_id</c>.</param>
/// <param name="RedirectUri">The <c>redirect_uri</c>.</param>
/// <param name="ResponseType">The <c>response_type</c>. Only <c>code</c> is supported.</param>
/// <param name="Scope">The space-delimited <c>scope</c>.</param>
/// <param name="State">The <c>state</c>, returned to the Client unchanged.</param>
/// <param name="CodeChallenge">The PKCE <c>code_challenge</c>.</param>
/// <param name="CodeChallengeMethod">The PKCE <c>code_challenge_method</c>. Only <c>S256</c> is supported.</param>
/// <param name="ResponseMode">The <c>response_mode</c>. Only <c>query</c> is supported.</param>
/// <param name="Nonce">The OpenID Connect <c>nonce</c>, returned unchanged in the ID Token.</param>
/// <param name="Prompt">The OpenID Connect <c>prompt</c>, space-delimited.</param>
/// <param name="MaxAge">The OpenID Connect <c>max_age</c> in seconds, unparsed.</param>
/// <param name="AcrValues">The OpenID Connect <c>acr_values</c>, space-delimited, in order of preference.</param>
/// <param name="UnsupportedParameter">
///     The first sent parameter of <see cref="UnsupportedParameterNames"/>, or null. Such requests must be rejected
///     instead of ignoring the parameter.
/// </param>
/// <param name="DuplicateParameters">Names of the known parameters that were sent more than once.</param>
/// <param name="Resources">
///     The values of <c>resource</c> (RFC 8707), which may be sent more than once, in the order sent. Empty values are
///     left out.
/// </param>
/// <param name="RequestUri">
///     The <c>request_uri</c>, or null. A value with <see cref="PushedAuthorizationRequest.RequestUriPrefix"/> refers
///     to a pushed authorization request (RFC 9126), any other value is not supported.
/// </param>
/// <param name="DpopJkt">
///     The <c>dpop_jkt</c> (RFC 9449, Section 10): the JWK Thumbprint of the key the Authorization Code is bound to,
///     or null.
/// </param>
/// <param name="UiLocales">
///     The OpenID Connect <c>ui_locales</c>: the languages the pages should be shown in, space-delimited, in order of
///     preference, or null. Only chooses the language of the pages; an unsupported value is ignored.
/// </param>
public sealed record AuthorizationRequest(
    string? ClientId,
    string? RedirectUri,
    string? ResponseType,
    string? Scope,
    string? State,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    string? ResponseMode,
    string? Nonce,
    string? Prompt,
    string? MaxAge,
    string? AcrValues,
    string? UnsupportedParameter,
    IReadOnlyCollection<string> DuplicateParameters,
    IReadOnlyList<string> Resources,
    string? RequestUri = null,
    string? DpopJkt = null,
    string? UiLocales = null)
{
    /// <summary>
    ///     Name of the <c>dpop_jkt</c> parameter (RFC 9449, Section 10).
    /// </summary>
    public const string DpopJktParameter = "dpop_jkt";

    /// <summary>
    ///     Name of the <c>request_uri</c> parameter.
    /// </summary>
    public const string RequestUriParameter = "request_uri";

    /// <summary>
    ///     Name of the repeatable <c>resource</c> parameter (RFC 8707).
    /// </summary>
    public const string ResourceParameter = "resource";

    /// <summary>
    ///     Name of the <c>ui_locales</c> parameter (OpenID Connect Core 1.0, Section 3.1.2.1).
    /// </summary>
    public const string UiLocalesParameter = "ui_locales";

    /// <summary>
    ///     Names of all parameters of an authorization request that Authora reads.
    /// </summary>
    public static readonly IReadOnlyList<string> ParameterNames =
    [
        "client_id",
        "redirect_uri",
        "response_type",
        "scope",
        "state",
        "code_challenge",
        "code_challenge_method",
        "response_mode",
        "nonce",
        "prompt",
        "max_age",
        "acr_values",
        DpopJktParameter,
        UiLocalesParameter,
        ResourceParameter
    ];

    /// <summary>
    ///     OpenID Connect parameters Authora does not support. They change the meaning of the request, so OpenID
    ///     Connect Core 1.0, Section 3.1.2.6, requires an error instead of ignoring them.
    /// </summary>
    public static readonly IReadOnlyList<string> UnsupportedParameterNames = ["request", RequestUriParameter, "registration"];

    /// <summary>
    ///     Creates the request from its parameters.
    /// </summary>
    /// <param name="getValues">Returns all values of a parameter by its name, or an empty list if it was not sent.</param>
    /// <returns>The authorization request.</returns>
    public static AuthorizationRequest FromParameters(Func<string, IReadOnlyList<string?>> getValues)
    {
        ArgumentNullException.ThrowIfNull(getValues);

        var duplicates = new List<string>();

        string? Get(string name)
        {
            var values = getValues(name);

            if (values.Count > 1)
            {
                duplicates.Add(name);
            }

            // RFC 6749, Section 3.1: parameters sent without a value are treated as if they were omitted.
            return values.Count == 0 || string.IsNullOrEmpty(values[0]) ? null : values[0];
        }

        return new AuthorizationRequest(
            Get("client_id"),
            Get("redirect_uri"),
            Get("response_type"),
            Get("scope"),
            Get("state"),
            Get("code_challenge"),
            Get("code_challenge_method"),
            Get("response_mode"),
            Get("nonce"),
            Get("prompt"),
            Get("max_age"),
            Get("acr_values"),
            UnsupportedParameterNames.FirstOrDefault(name => getValues(name).Any(value => !string.IsNullOrEmpty(value))),
            duplicates,
            getValues(ResourceParameter).Where(value => !string.IsNullOrEmpty(value)).Select(value => value!).ToList(),
            Get(RequestUriParameter),
            Get(DpopJktParameter),
            Get(UiLocalesParameter));
    }

    /// <summary>
    ///     Whether the request refers to a pushed authorization request with its <c>request_uri</c> (RFC 9126).
    /// </summary>
    public bool IsPushedReference => RequestUri?.StartsWith(PushedAuthorizationRequest.RequestUriPrefix, StringComparison.Ordinal) == true;

    /// <summary>
    ///     The parameters of <see cref="ParameterNames"/> that were sent, without <c>request_uri</c> and the other
    ///     unsupported ones: the single-valued ones first, then every <c>resource</c>.
    /// </summary>
    /// <returns>The names and values, to send the request again or to store it.</returns>
    public List<KeyValuePair<string, string>> ToParameters()
    {
        var parameters = new List<KeyValuePair<string, string?>>
        {
            new("client_id", ClientId),
            new("redirect_uri", RedirectUri),
            new("response_type", ResponseType),
            new("scope", Scope),
            new("state", State),
            new("code_challenge", CodeChallenge),
            new("code_challenge_method", CodeChallengeMethod),
            new("response_mode", ResponseMode),
            new("nonce", Nonce),
            new("prompt", Prompt),
            new("max_age", MaxAge),
            new("acr_values", AcrValues),
            new(DpopJktParameter, DpopJkt),
            new(UiLocalesParameter, UiLocales)
        };

        return parameters
            .Where(parameter => parameter.Value is not null)
            .Select(parameter => new KeyValuePair<string, string>(parameter.Key, parameter.Value!))
            .Concat(Resources.Select(resource => new KeyValuePair<string, string>(ResourceParameter, resource)))
            .ToList();
    }
}
