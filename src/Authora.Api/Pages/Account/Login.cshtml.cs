// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Api.Authentication;
using Authora.Api.RateLimiting;
using Authora.Core.Application.Account.EmailCode;
using Authora.Core.Application.Account.RequestEmailVerification;
using Authora.Core.Application.Account.RequestPasswordReset;
using Authora.Core.Application.Account.SignIn;
using Authora.Core.Application.ExternalSignIn;
using Authora.Core.Application.ExternalSignIn.GetProviders;
using Authora.Core.Application.Passkeys.SignIn;
using Authora.Core.Application.Registration;
using Authora.Core.Application.Registration.Request;
using Authora.Core.Application.SignInPolicies.Get;
using Authora.Core.Application.Users.SetPassword;
using UserEntity = Authora.Core.Domain.Entities.User;
using SignInResult = Authora.Core.Application.Account.SignIn.SignInResult;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Authora.Api.Pages.Account;

/// <summary>
///     The sign-in page. After signing in, the User is sent back to the local <see cref="ReturnUrl"/>,
///     e.g. the pending authorization request.
/// </summary>
/// <param name="signInService">The Service to check the credentials and start a Session.</param>
/// <param name="requestPasswordResetService">Tells whether the page offers "Forgot password?".</param>
/// <param name="requestEmailVerificationService">Tells whether the page offers a signed-in User a new email verification link.</param>
/// <param name="getSignInProvidersService">The Service to list the external identity providers, one button each.</param>
/// <param name="continuation">Continues the sign-in in the browser.</param>
/// <param name="getSignInPolicyService">The Service to get which ways to sign in are on.</param>
/// <param name="passkeySignInService">The Service to sign in with a passkey.</param>
/// <param name="startPasskeySignInService">The Service to start a sign-in with a passkey.</param>
/// <param name="requestEmailCodeService">The Service to send a code by email.</param>
/// <param name="requestRegistrationService">Tells whether the page offers "Create an account".</param>
/// <remarks>
///     A User who enrolled a second factor is sent on to <see cref="SecondFactorModel"/> after the password, with a
///     pending sign-in in its own cookie instead of a Session.
/// </remarks>
[EnableRateLimiting(RateLimitPolicies.SignIn)]
public sealed class LoginModel(
    SignInService signInService,
    RequestEmailCodeService requestEmailCodeService,
    StartPasskeySignInService startPasskeySignInService,
    PasskeySignInService passkeySignInService,
    GetSignInPolicyService getSignInPolicyService,
    SignInContinuation continuation,
    RequestPasswordResetService requestPasswordResetService,
    RequestEmailVerificationService requestEmailVerificationService,
    GetSignInProvidersService getSignInProvidersService,
    RequestRegistrationService requestRegistrationService) : PageModel
{
    /// <summary>
    ///     Whether the page links to the registration page: registration is enabled and email delivery is configured.
    /// </summary>
    public bool CanRegister { get; private set; }

    /// <summary>
    ///     The registration page, with the way back to the <see cref="ReturnUrl"/>.
    /// </summary>
    /// <remarks>
    ///     Without a <see cref="ReturnUrl"/>, the person continues to their account once it is created.
    /// </remarks>
    public string RegisterUrl => !string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl)
        ? $"{RegistrationLink.RegisterPath}?returnUrl={Uri.EscapeDataString(ReturnUrl)}"
        : RegistrationLink.RegisterPath;

    /// <summary>
    ///     Whether the page links to the "Forgot password?" page: email delivery is configured and the self-service reset
    ///     is enabled.
    /// </summary>
    public bool CanResetPassword => OffersPassword && requestPasswordResetService.IsAvailable;

    /// <summary>
    ///     Whether the page asks for a password.
    /// </summary>
    public bool OffersPassword { get; private set; } = true;

    /// <summary>
    ///     Whether the page offers a code by email instead of the password.
    /// </summary>
    public bool OffersEmailCode { get; private set; }

    /// <summary>
    ///     Whether the page offers to sign in with a passkey alone. Only then it runs a script.
    /// </summary>
    public bool OffersPasskey { get; private set; }

    /// <summary>
    ///     Shown when the passkey was not accepted.
    /// </summary>
    public const string PasskeyFailedMessage = "You could not be signed in with this passkey. Try another one, or another way to sign in.";

    /// <summary>
    ///     The same message for every failure, so the page does not reveal whether an Email exists.
    /// </summary>
    public const string InvalidCredentialsMessage = "The email or password is incorrect, or the account cannot sign in right now.";

    /// <summary>
    ///     The Email entered by the User.
    /// </summary>
    [BindProperty]
    [Required]
    [StringLength(UserEntity.EmailMaxLength)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    ///     The password entered by the User. Never shown again on the page.
    /// </summary>
    [BindProperty]
    [Required]
    [StringLength(PasswordPolicy.MaxLength)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    /// <summary>
    ///     The local URL to return to after signing in. Other URLs are ignored, so the page is not an open redirect.
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    /// <summary>
    ///     The error to show, or null.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    ///     Whether the User is already signed in.
    /// </summary>
    public bool IsSignedIn => User.Identity?.IsAuthenticated == true;

    /// <summary>
    ///     The Email of the signed-in User, or null.
    /// </summary>
    public string? SignedInEmail => User.FindFirst(SessionClaimTypes.Email)?.Value;

    /// <summary>
    ///     Whether the signed-in User's Email is not verified and a new link can be requested, so the page, which the User
    ///     sees after signing in without a <see cref="ReturnUrl"/>, offers one.
    /// </summary>
    public bool CanRequestEmailVerification { get; private set; }

    /// <summary>
    ///     The enabled external identity providers, one button each, in their order.
    /// </summary>
    public IReadOnlyList<SignInProviderResponse> Providers { get; private set; } = [];

    /// <summary>
    ///     The URL of the button of a provider, with the way back to the <see cref="ReturnUrl"/>.
    /// </summary>
    /// <param name="provider">The provider.</param>
    /// <returns>The URL that starts the sign-in through the provider.</returns>
    public string GetProviderUrl(SignInProviderResponse provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        return $"{ExternalSignInOptions.GetStartPath(provider.Slug)}?returnUrl={Uri.EscapeDataString(GetSafeReturnUrl())}";
    }

    /// <summary>
    ///     Shows the sign-in form, or that the User is signed in.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the page is ready.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadMethodsAsync(cancellationToken);

        // Only the page for a signed-in User without a ReturnUrl shows the notice, see Login.cshtml.
        if (IsSignedIn && ReturnUrl is null)
        {
            var userId = User.GetUserId();

            CanRequestEmailVerification = await requestEmailVerificationService.CanRequestAsync(userId, cancellationToken);
        }
    }

    /// <summary>
    ///     Checks the credentials, starts a new Session and returns to the <see cref="ReturnUrl"/>.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A redirect to the <see cref="ReturnUrl"/>, or the page with an error.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await FailedAsync(InvalidCredentialsMessage, cancellationToken);
        }

        var result = await signInService.ExecuteAsync(Email, Password, cancellationToken);

        return await continuation.ContinueAsync(this, result, GetSafeReturnUrl(), cancellationToken)
            ?? await FailedAsync(InvalidCredentialsMessage, cancellationToken);
    }

    /// <summary>
    ///     Sends a code by email instead of checking a password.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A redirect to the page for the code, also if no code was sent.</returns>
    public async Task<IActionResult> OnPostEmailCodeAsync(CancellationToken cancellationToken)
    {
        // Part of the same form, but not needed.
        ModelState.Remove(nameof(Password));

        if (!ModelState.IsValid)
        {
            return await FailedAsync("Enter your email address.", cancellationToken);
        }

        return await requestEmailCodeService.ExecuteAsync(Email, cancellationToken) is { } token
            ? (await continuation.ContinueAsync(this, SignInResult.EmailCodeSent(token), GetSafeReturnUrl(), cancellationToken))!
            : await FailedAsync("Signing in with a code is turned off.", cancellationToken);
    }

    /// <summary>
    ///     Creates the options for the passkey dialog of the browser.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The options as JSON, or 404 if passkey sign-in is turned off.</returns>
    public async Task<IActionResult> OnPostPasskeyOptionsAsync(CancellationToken cancellationToken)
    {
        return await startPasskeySignInService.ExecuteAsync(cancellationToken) is { } options
            ? Content(options, "application/json")
            : NotFound();
    }

    /// <summary>
    ///     Signs in with the response of the passkey dialog.
    /// </summary>
    /// <param name="credential">The response as JSON.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A redirect, or the page with an error.</returns>
    public async Task<IActionResult> OnPostPasskeyAsync([FromForm] string? credential, CancellationToken cancellationToken)
    {
        var result = await passkeySignInService.ExecuteAsync(credential, cancellationToken);

        return await continuation.ContinueAsync(this, result, GetSafeReturnUrl(), cancellationToken)
            ?? await FailedAsync(PasskeyFailedMessage, cancellationToken);
    }

    private async Task LoadMethodsAsync(CancellationToken cancellationToken)
    {
        var policy = await getSignInPolicyService.ExecuteAsync(cancellationToken);

        OffersPassword = policy.PasswordEnabled;
        OffersEmailCode = policy.EmailCodeEnabled && policy.EmailEnabled;
        OffersPasskey = policy.PasskeyEnabled;
        Providers = await getSignInProvidersService.ExecuteAsync(cancellationToken);
        CanRegister = await requestRegistrationService.IsAvailableAsync(cancellationToken);

        if (OffersPasskey)
        {
            Response.Headers.ContentSecurityPolicy = SecurityHeadersPageFilter.ScriptContentSecurityPolicy;
        }
    }

    private async Task<PageResult> FailedAsync(string message, CancellationToken cancellationToken)
    {
        Password = string.Empty;
        ErrorMessage = message;
        await LoadMethodsAsync(cancellationToken);

        return Page();
    }

    private string GetSafeReturnUrl()
    {
        return !string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl)
            ? ReturnUrl
            : SessionAuthenticationHandler.SignInPath;
    }
}
