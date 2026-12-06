// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Diagnostics;
using System.Globalization;

using Authora.Api.Authentication;
using Authora.Api.Pages.Account;
using Authora.Core.Application.Consents.Check;
using Authora.Core.Application.Consents.Remember;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.OAuth.Authorize;
using Authora.Core.Application.OAuth.PushedAuthorization.Consume;
using Authora.Core.Telemetry;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Authora.Api.Pages.OAuth;

/// <summary>
///     The authorization endpoint (RFC 6749, Section 3.1). Validates the authorization request, makes sure the User
///     is signed in, asks for consent and sends the Authorization Code or the error back to the Client.
/// </summary>
/// <remarks>
///     <para>
///         Consent policy: approving a third-party Client is remembered as the User's Consent, so the User is only
///         asked again when the Client requests a Scope the Consent does not contain yet. First-party Clients, e.g.
///         the admin interface, get the code without asking. <c>prompt=consent</c> always shows the screen. The
///         consent form repeats the request parameters, so they are validated again when it is submitted. The
///         antiforgery token binds the form to the signed-in User.
///     </para>
///     <para>
///         OpenID Connect: <c>prompt=login</c>, <c>prompt=select_account</c> and an exceeded <c>max_age</c> send a
///         signed-in User to the sign-in page again. <c>prompt=none</c> never shows a page: a signed-in User gets the
///         code if no consent is needed, otherwise it is answered with <c>login_required</c>,
///         <c>interaction_required</c> or <c>consent_required</c>.
///     </para>
///     <para>
///         Multi-factor authentication: if the Client requires it, the request asks for it with <c>acr_values</c>,
///         or MFA is required for administrators and the request contains <c>authora.admin</c>, a Session without
///         enough factors is stepped up first, and a User without a second factor sets one up, see
///         <see cref="CheckAuthenticationRequirementService"/>. Both pages return to the same request.
///     </para>
///     <para>
///         Pushed authorization requests (RFC 9126): a request with <c>client_id</c> and a <c>request_uri</c> from
///         <c>POST /oauth/par</c> is loaded from the database; its other parameters are ignored. The sign-in, second
///         factor and consent pages return to the same reference, and the request is consumed when the authorization
///         response (code or error) is sent, so it leads to exactly one response.
///     </para>
/// </remarks>
/// <param name="validateAuthorizationRequestService">The Service to validate the request.</param>
/// <param name="checkConsentService">The Service to check whether the User must be asked for consent.</param>
/// <param name="rememberConsentService">The Service to remember the approval of the User.</param>
/// <param name="checkAuthenticationRequirementService">The Service to check whether the Session is strong enough.</param>
/// <param name="issueAuthorizationCodeService">The Service to issue the Authorization Code.</param>
/// <param name="consumePushedAuthorizationRequestService">The Service to consume a pushed request before an error response.</param>
/// <param name="options">The OAuth settings with the Issuer.</param>
/// <param name="timeProvider">The clock for <c>max_age</c>.</param>
/// <param name="antiforgery">Validates the antiforgery token of the consent form.</param>
/// <param name="metrics">Counts the error responses.</param>
[IgnoreAntiforgeryToken]
public sealed class AuthorizeModel(
    ValidateAuthorizationRequestService validateAuthorizationRequestService,
    CheckConsentService checkConsentService,
    RememberConsentService rememberConsentService,
    CheckAuthenticationRequirementService checkAuthenticationRequirementService,
    IssueAuthorizationCodeService issueAuthorizationCodeService,
    ConsumePushedAuthorizationRequestService consumePushedAuthorizationRequestService,
    IOptions<OAuthOptions> options,
    TimeProvider timeProvider,
    IAntiforgery antiforgery,
    AuthoraMetrics metrics) : PageModel
{
    // The span of the current request, for the result.
    private Activity? _activity;

    /// <summary>
    ///     Name of the consent form field with the pressed button. Only the consent form sends it.
    /// </summary>
    public const string DecisionField = "decision";

    /// <summary>
    ///     Value of the decision button to approve the request.
    /// </summary>
    public const string AllowDecision = "allow";

    /// <summary>
    ///     The valid request to ask consent for, or null if an error is shown.
    /// </summary>
    public ValidatedAuthorizationRequest? ConsentRequest { get; private set; }

    /// <summary>
    ///     The request parameters, repeated as hidden fields of the consent form. <c>resource</c> can occur more than
    ///     once. For a pushed request only <c>client_id</c> and <c>request_uri</c>.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> Parameters { get; private set; } = [];

    /// <summary>
    ///     The error that cannot be sent to the Client and is shown to the User instead, or null.
    /// </summary>
    public string? ErrorDescription { get; private set; }

    /// <summary>
    ///     The Email of the signed-in User.
    /// </summary>
    public string? SignedInEmail => User.FindFirst(SessionClaimTypes.Email)?.Value;

    /// <summary>
    ///     The origin of the Redirect URI, shown so the User sees where they will be sent.
    /// </summary>
    public string? RedirectOrigin => ConsentRequest is null
        ? null
        : new Uri(ConsentRequest.RedirectUri).GetLeftPart(UriPartial.Authority);

    /// <summary>
    ///     Validates the authorization request and shows the consent screen.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The consent screen, a redirect to the sign-in page, or the error.</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        using var activity = _activity = AuthoraTelemetry.StartActivity(AuthoraTelemetry.Spans.Authorize);

        var request = AuthorizationRequest.FromParameters(name => Request.Query[name].ToArray());
        var result = await validateAuthorizationRequestService.ExecuteAsync(request, cancellationToken);

        if (!result.IsValid)
        {
            return await ErrorAsync(request, result, cancellationToken);
        }

        var validated = result.Request;
        activity?.SetTag(AuthoraTelemetry.Attributes.ClientId, validated.Client.Id.ToString());

        // Validated before signing in, so Users are not asked to sign in for a request that would fail anyway.
        var mustSignIn = User.Identity?.IsAuthenticated != true
            || validated.RequiresSignIn(GetAuthenticatedAt(), timeProvider.GetUtcNow().UtcDateTime);

        // Without a sign-in the User is unknown, so the Session and the Consent are only checked once the User is back
        // from signing in.
        var requirement = mustSignIn
            ? AuthenticationRequirement.Satisfied
            : await CheckSessionStrengthAsync(validated, cancellationToken);

        var mustConsent = !mustSignIn
            && requirement == AuthenticationRequirement.Satisfied
            && await checkConsentService.ExecuteAsync(validated, GetUserId(), cancellationToken) == ConsentCheckResult.Required;

        if (validated.Prompts.Contains(PromptValues.None))
        {
            if (!mustSignIn && requirement == AuthenticationRequirement.Satisfied && !mustConsent)
            {
                return await IssueCodeAsync(validated, cancellationToken);
            }

            var (error, description) = mustSignIn
                ? (OAuthErrors.LoginRequired, "The User must sign in.")
                : requirement != AuthenticationRequirement.Satisfied
                    ? (OAuthErrors.InteractionRequired, "The User must complete or set up another factor.")
                    : (OAuthErrors.ConsentRequired, "The User must consent.");

            return await RedirectToClientAsync(validated, new Dictionary<string, string?>
            {
                ["error"] = error,
                ["error_description"] = description,
                ["state"] = validated.State
            }, cancellationToken);
        }

        if (mustSignIn)
        {
            return SignIn(request, validated);
        }

        if (requirement != AuthenticationRequirement.Satisfied)
        {
            return RedirectToMissingFactor(request, validated, requirement);
        }

        if (!mustConsent)
        {
            return await IssueCodeAsync(validated, cancellationToken);
        }

        return ShowConsent(request, validated);
    }

    /// <summary>
    ///     Handles the decision of the User on the consent screen: issues an Authorization Code or sends
    ///     <c>access_denied</c> to the Client. A POST without a decision is an authorization request sent with POST
    ///     (OpenID Connect Core 1.0, Section 3.1.2.1), which is redirected to the same request as GET.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A redirect to the Client, a redirect to the sign-in page, or the error.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!Request.HasFormContentType || !Request.Form.TryGetValue(DecisionField, out var decision))
        {
            return RedirectToGet();
        }

        // The page ignores antiforgery tokens, so that Clients can POST authorization requests; consent needs one.
        if (!await antiforgery.IsRequestValidAsync(HttpContext))
        {
            return BadRequest();
        }

        using var activity = _activity = AuthoraTelemetry.StartActivity(AuthoraTelemetry.Spans.Authorize);

        var request = AuthorizationRequest.FromParameters(name => Request.Form[name].ToArray());
        var result = await validateAuthorizationRequestService.ExecuteAsync(request, cancellationToken);

        if (!result.IsValid)
        {
            return await ErrorAsync(request, result, cancellationToken);
        }

        var validated = result.Request;
        activity?.SetTag(AuthoraTelemetry.Attributes.ClientId, validated.Client.Id.ToString());

        if (User.Identity?.IsAuthenticated != true)
        {
            // Start over from the GET request, so the User sees the consent screen again after signing in.
            return SignIn(request, validated);
        }

        if (decision != AllowDecision)
        {
            return await RedirectToClientAsync(validated, new Dictionary<string, string?>
            {
                ["error"] = OAuthErrors.AccessDenied,
                ["error_description"] = "The User denied the request.",
                ["state"] = validated.State
            }, cancellationToken);
        }

        // Checked again, because the consent screen may have been open for longer than max_age allows. Denying needs
        // no recent sign-in, so only approving is checked.
        if (validated.RequiresSignIn(GetAuthenticatedAt(), timeProvider.GetUtcNow().UtcDateTime))
        {
            return SignIn(request, validated);
        }

        // Checked again: the Client may require multi-factor authentication since the consent screen was shown.
        var requirement = await CheckSessionStrengthAsync(validated, cancellationToken);

        if (requirement != AuthenticationRequirement.Satisfied)
        {
            return RedirectToMissingFactor(request, validated, requirement);
        }

        // Remembered before the code is issued, so the code of a third-party Client is bound to the Consent.
        await rememberConsentService.ExecuteAsync(validated, GetUserId(), cancellationToken);

        return await IssueCodeAsync(validated, cancellationToken);
    }

    /// <summary>
    ///     Sends an authorization request that came as POST to the same URL as GET, with all form fields as query
    ///     parameters, including unknown and repeated ones, so it is validated exactly like a GET request.
    /// </summary>
    /// <remarks>
    ///     A Client's form POST is a cross-site request, so the browser does not send the <c>SameSite=Lax</c> Session
    ///     cookie with it, and a signed-in User would have to sign in again, or get <c>login_required</c> for
    ///     <c>prompt=none</c>. The GET that follows the redirect is a top-level navigation and carries the cookie.
    /// </remarks>
    private StatusCodeResult RedirectToGet()
    {
        var fields = Request.HasFormContentType ? Request.Form : FormCollection.Empty;
        var query = QueryString.Create(fields);

        Response.Headers.Location = $"{Request.PathBase}{Request.Path}{query}";

        return StatusCode(StatusCodes.Status303SeeOther);
    }

    /// <summary>
    ///     Issues the Authorization Code for the signed-in User and sends it to the Client.
    /// </summary>
    private async Task<IActionResult> IssueCodeAsync(ValidatedAuthorizationRequest validated, CancellationToken cancellationToken)
    {
        var sessionId = Guid.Parse(User.FindFirst(SessionClaimTypes.SessionId)!.Value);
        var code = await issueAuthorizationCodeService.ExecuteAsync(
            validated,
            GetUserId(),
            sessionId,
            GetAuthenticatedAt(),
            GetAuthenticationMethods(),
            cancellationToken);

        if (code is null)
        {
            return PushedRequestUsed();
        }

        _activity.SetResult("code_issued");

        return RedirectToClient(validated.RedirectUri, new Dictionary<string, string?>
        {
            ["code"] = code,
            ["state"] = validated.State
        });
    }

    /// <summary>
    ///     Sends the User to the sign-in page, and from there back to the authorization request.
    /// </summary>
    /// <remarks>
    ///     The way back leaves out the values of <c>prompt</c> that require a new sign-in and <c>max_age</c>, which the
    ///     new sign-in satisfies, so the User is not sent to the sign-in page again and again. The ID Token always
    ///     contains <c>auth_time</c>, so the Client can still check them. A pushed request cannot be changed; a sign-in
    ///     during its interaction satisfies them instead, see <see cref="ValidatedAuthorizationRequest.RequiresSignIn"/>.
    /// </remarks>
    private ChallengeResult SignIn(AuthorizationRequest request, ValidatedAuthorizationRequest validated)
    {
        _activity.SetResult("sign_in_required");

        var parameters = GetReturnParameters(request, validated);

        if (!validated.IsPushed)
        {
            var prompts = (request.Prompt ?? string.Empty)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(prompt => prompt is not (PromptValues.Login or PromptValues.SelectAccount))
                .ToList();

            parameters.RemoveAll(parameter => parameter.Key is "max_age" or "prompt");

            if (prompts.Count > 0)
            {
                parameters.Add(new("prompt", string.Join(' ', prompts)));
            }
        }

        return Challenge(new AuthenticationProperties { RedirectUri = GetAuthorizeUrl(parameters) });
    }

    /// <summary>
    ///     Sends a signed-in User whose Session is not strong enough to complete another factor (step-up) or to set one
    ///     up, and from there back to the same authorization request, which is then checked again.
    /// </summary>
    private LocalRedirectResult RedirectToMissingFactor(
        AuthorizationRequest request,
        ValidatedAuthorizationRequest validated,
        AuthenticationRequirement requirement)
    {
        _activity.SetResult(requirement == AuthenticationRequirement.Enrollment ? "enrollment_required" : "step_up_required");

        var page = requirement == AuthenticationRequirement.Enrollment ? AuthenticatorModel.PagePath : StepUpModel.PagePath;
        var returnUrl = GetAuthorizeUrl(GetReturnParameters(request, validated));

        return LocalRedirect($"{page}?returnUrl={Uri.EscapeDataString(returnUrl)}");
    }

    /// <summary>
    ///     Checks whether the Session of the signed-in User is strong enough for the request.
    /// </summary>
    private Task<AuthenticationRequirement> CheckSessionStrengthAsync(ValidatedAuthorizationRequest validated, CancellationToken cancellationToken)
    {
        return checkAuthenticationRequirementService.ExecuteAsync(validated, GetUserId(), GetAuthenticationMethods(), cancellationToken);
    }

    /// <summary>
    ///     The URL of the authorization request as GET, with the given parameters.
    /// </summary>
    private string GetAuthorizeUrl(IEnumerable<KeyValuePair<string, string>> parameters)
    {
        return QueryHelpers.AddQueryString(
            $"{Request.PathBase}{Request.Path}",
            parameters.Select(parameter => new KeyValuePair<string, string?>(parameter.Key, parameter.Value)));
    }

    /// <summary>
    ///     The authentication methods the User completed in the Session, from the Session.
    /// </summary>
    private List<string> GetAuthenticationMethods()
    {
        return User.FindAll(SessionClaimTypes.AuthenticationMethod).Select(claim => claim.Value).ToList();
    }

    /// <summary>
    ///     The Id of the signed-in User, from the Session.
    /// </summary>
    private Guid GetUserId()
    {
        return Guid.Parse(User.FindFirst(SessionClaimTypes.Subject)!.Value);
    }

    /// <summary>
    ///     When the signed-in User last authenticated in the Session (sign-in or step-up), from the Session.
    /// </summary>
    private DateTime GetAuthenticatedAt()
    {
        var value = User.FindFirst(SessionClaimTypes.AuthenticationTime)!.Value;

        return DateTimeOffset.FromUnixTimeSeconds(long.Parse(value, CultureInfo.InvariantCulture)).UtcDateTime;
    }

    private PageResult ShowConsent(AuthorizationRequest request, ValidatedAuthorizationRequest validated)
    {
        _activity.SetResult("consent_required");

        ConsentRequest = validated;
        Parameters = GetReturnParameters(request, validated);

        return Page();
    }

    private async Task<IActionResult> ErrorAsync(
        AuthorizationRequest request,
        AuthorizationRequestValidationResult result,
        CancellationToken cancellationToken)
    {
        CountError(result.Error);

        if (result.ErrorRedirectUri is null)
        {
            // The Client or Redirect URI is invalid, so the error must not be sent anywhere (RFC 6749, Section 4.1.2.1).
            return ShowError(result.ErrorDescription);
        }

        if (result.PushedAuthorizationRequestId is { } pushedRequestId
            && !await consumePushedAuthorizationRequestService.ExecuteAsync(pushedRequestId, request.ClientId!, cancellationToken))
        {
            return PushedRequestUsed();
        }

        return RedirectToClient(result.ErrorRedirectUri, new Dictionary<string, string?>
        {
            ["error"] = result.Error,
            ["error_description"] = result.ErrorDescription,
            ["state"] = result.State
        });
    }

    /// <summary>
    ///     Sends an error response to the Client. A pushed request is consumed first, so its reference leads to only
    ///     one response.
    /// </summary>
    private async Task<IActionResult> RedirectToClientAsync(
        ValidatedAuthorizationRequest validated,
        Dictionary<string, string?> parameters,
        CancellationToken cancellationToken)
    {
        CountError(parameters.GetValueOrDefault("error"));

        if (validated.PushedAuthorizationRequestId is { } pushedRequestId
            && !await consumePushedAuthorizationRequestService.ExecuteAsync(pushedRequestId, validated.Client.Id.ToString(), cancellationToken))
        {
            return PushedRequestUsed();
        }

        return RedirectToClient(validated.RedirectUri, parameters);
    }

    /// <summary>
    ///     Shows that the reference of a pushed request was used for another response, e.g. in a second tab, or expired
    ///     while the User was signing in. Nothing is sent to the Client.
    /// </summary>
    /// <summary>
    ///     Counts an error response, sent to the Client or shown to the User, and records it on the span.
    /// </summary>
    private void CountError(string? error)
    {
        if (error is null)
        {
            return;
        }

        metrics.TokenError(AuthoraMetrics.Endpoints.Authorize, error);
        _activity.SetResult("error");
        _activity.SetOAuthError(error);
    }

    private PageResult PushedRequestUsed()
    {
        _activity.SetResult("request_used");

        return ShowError("The request was already completed or has expired. Return to the application and start again.");
    }

    private PageResult ShowError(string? description)
    {
        ErrorDescription = description;
        Response.StatusCode = StatusCodes.Status400BadRequest;

        return Page();
    }

    /// <summary>
    ///     Sends the response to the validated Redirect URI. Adds <c>iss</c>, so the Client can detect mix-up attacks
    ///     (RFC 9207). Uses 303 See Other, so the browser does not repeat a POST at the Client (OAuth 2.1, Section 7.5.2).
    /// </summary>
    private StatusCodeResult RedirectToClient(string redirectUri, Dictionary<string, string?> parameters)
    {
        parameters["iss"] = options.Value.Issuer;

        var location = QueryHelpers.AddQueryString(
            redirectUri,
            parameters.Where(parameter => parameter.Value is not null));

        Response.Headers.Location = location;

        return StatusCode(StatusCodes.Status303SeeOther);
    }

    /// <summary>
    ///     The parameters that lead back to the same request after the sign-in, second factor or consent page: those
    ///     of the request, or for a pushed request only <c>client_id</c> and <c>request_uri</c>, so its parameters
    ///     never pass through the browser.
    /// </summary>
    private static List<KeyValuePair<string, string>> GetReturnParameters(AuthorizationRequest request, ValidatedAuthorizationRequest validated)
    {
        return validated.IsPushed
            ?
            [
                new("client_id", request.ClientId!),
                new(AuthorizationRequest.RequestUriParameter, request.RequestUri!)
            ]
            : request.ToParameters();
    }
}
