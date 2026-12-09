// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Api.RateLimiting;
using Authora.Core.Application.Account;
using Authora.Core.Application.Account.AcceptInvitation;
using Authora.Core.Application.Account.RequestPasswordReset;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.SignInPolicies.Get;
using Authora.Core.Application.Users.SetPassword;
using Authora.Core.Domain.Exceptions;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Authora.Api.Pages.Account;

/// <summary>
///     The page an invitation opens, where a new User chooses their password.
/// </summary>
/// <remarks>
///     Opening the link does not use it up, so a mail scanner that follows links does not break it; only setting the
///     password does.
/// </remarks>
/// <param name="acceptInvitationService">The Service to check the link and set the password.</param>
/// <param name="requestPasswordResetService">Tells whether the User can request a link themselves.</param>
/// <param name="continuation">Continues the sign-in in the browser.</param>
/// <param name="getSignInPolicyService">The Service to get which ways to sign in are on.</param>
[EnableRateLimiting(RateLimitPolicies.PasswordReset)]
public sealed class InvitationModel(
    AcceptInvitationService acceptInvitationService,
    RequestPasswordResetService requestPasswordResetService,
    GetSignInPolicyService getSignInPolicyService,
    SignInContinuation continuation) : PageModel
{
    /// <summary>
    ///     The message for a link that does not work.
    /// </summary>
    public const string InvalidLinkMessage = "This invitation does not work anymore. It may have expired, been used already, or been replaced by a newer one.";

    /// <summary>
    ///     The message when the User was changed at the same time.
    /// </summary>
    public const string ConflictMessage = "Your account was changed at the same time, so nothing was saved. Please try again.";

    /// <summary>
    ///     The one-time token from the link. Kept in the form, so it is sent again with the password.
    /// </summary>
    [BindProperty(SupportsGet = true, Name = InvitationLink.TokenParameter)]
    [StringLength(EmailTokenRedeemer.MaxTokenLength)]
    public string? Token { get; set; }

    /// <summary>
    ///     The password. Never shown again on the page.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter a password.")]
    [StringLength(PasswordPolicy.MaxLength, MinimumLength = PasswordPolicy.MinLength, ErrorMessage = "The password must be {2} to {1} characters long.")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    /// <summary>
    ///     The password again, against typing errors. Never shown again on the page.
    /// </summary>
    [BindProperty]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;

    /// <summary>
    ///     The Email of the invited User, or null if the link does not work and no form is shown.
    /// </summary>
    public string? Email { get; private set; }

    /// <summary>
    ///     Whether the password has just been set.
    /// </summary>
    public bool Accepted { get; private set; }

    /// <summary>
    ///     The error to show, or null.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    ///     Whether the User can request a link on the "Forgot password?" page.
    /// </summary>
    public bool CanRequestLink => OffersPassword && requestPasswordResetService.IsAvailable;

    /// <summary>
    ///     Whether the User can choose a password.
    /// </summary>
    public bool OffersPassword { get; private set; } = true;

    /// <summary>
    ///     Whether the User can continue without a password.
    /// </summary>
    public bool OffersNoPassword { get; private set; }

    /// <summary>
    ///     Shows the form if the link works.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The page with the form, or with an error if the link does not work.</returns>
    public Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        return ShowFormAsync(null, cancellationToken);
    }

    /// <summary>
    ///     Uses up the link and sets the password.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The page with a confirmation or an error.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowFormAsync(ModelState.Values.SelectMany(entry => entry.Errors).First().ErrorMessage, cancellationToken);
        }

        try
        {
            Accepted = await acceptInvitationService.ExecuteAsync(new AcceptInvitationRequest(Token ?? string.Empty, NewPassword), cancellationToken);
            ErrorMessage = Accepted ? null : InvalidLinkMessage;
        }
        catch (DomainValidationException exception)
        {
            return await ShowFormAsync(exception.Message, cancellationToken);
        }
        catch (ConflictException)
        {
            return await ShowFormAsync(ConflictMessage, cancellationToken);
        }

        ClearInput();

        return Page();
    }

    /// <summary>
    ///     Accepts the link without a password, signs the User in and lets them set up how they sign in from now on.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A redirect, or the page with an error.</returns>
    public async Task<IActionResult> OnPostContinueAsync(CancellationToken cancellationToken)
    {
        var policy = await getSignInPolicyService.ExecuteAsync(cancellationToken);

        if (!AllowsNoPassword(policy))
        {
            return await ShowFormAsync(null, cancellationToken);
        }

        var next = policy.PasskeyEnabled
            ? PasskeysModel.PagePath
            : policy.EmailCodeEnabled ? AccountModel.PagePath : ExternalAccountsModel.PagePath;

        try
        {
            var result = await acceptInvitationService.ContinueWithoutPasswordAsync(Token, cancellationToken);

            return await continuation.ContinueAsync(this, result, next, cancellationToken)
                ?? await ShowFormAsync(null, cancellationToken);
        }
        catch (ConflictException)
        {
            return await ShowFormAsync(ConflictMessage, cancellationToken);
        }
    }

    // With only passwords on, a User without one could not sign in again.
    private static bool AllowsNoPassword(SignInPolicyResponse policy)
        => policy.PasskeyEnabled || policy.EmailCodeEnabled || !policy.PasswordEnabled;

    // Invalid input and conflicts do not use up the link, so the form stays as long as the link works.
    private async Task<IActionResult> ShowFormAsync(string? error, CancellationToken cancellationToken)
    {
        var policy = await getSignInPolicyService.ExecuteAsync(cancellationToken);

        OffersPassword = policy.PasswordEnabled;
        OffersNoPassword = AllowsNoPassword(policy);
        Email = (await acceptInvitationService.GetInvitedUserAsync(Token, cancellationToken))?.Email;
        ErrorMessage = Email is null ? InvalidLinkMessage : error;

        ClearInput();

        return Page();
    }

    // The input helpers prefer the posted values, so they are removed from the ModelState as well.
    private void ClearInput()
    {
        NewPassword = string.Empty;
        ConfirmPassword = string.Empty;
        ModelState.Clear();
    }
}
