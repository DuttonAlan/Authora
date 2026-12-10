// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Api.RateLimiting;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Registration;
using Authora.Core.Application.Registration.Confirm;
using Authora.Core.Application.Registration.Request;
using Authora.Core.Application.SignInPolicies.Get;
using Authora.Core.Application.Users.SetPassword;
using Authora.Core.Domain.Exceptions;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Authora.Api.Pages.Account;

/// <summary>
///     The page the link of a registration opens, where the person confirms it, choosing a password if the sign-in
///     policy uses passwords. Creates the account and signs the person in, or leaves the account waiting for approval.
/// </summary>
/// <remarks>
///     Opening the link does not use it up, so a mail scanner that follows links does not create the account; only the
///     form does. Not found while registration is off or email delivery is not configured.
/// </remarks>
/// <param name="confirmRegistrationService">The Service to check the link and create the account.</param>
/// <param name="requestRegistrationService">Tells whether registration is available.</param>
/// <param name="getSignInPolicyService">Tells whether Users sign in with a password.</param>
/// <param name="continuation">Continues the sign-in in the browser.</param>
[EnableRateLimiting(RateLimitPolicies.Registration)]
public sealed class RegisterConfirmModel(
    ConfirmRegistrationService confirmRegistrationService,
    RequestRegistrationService requestRegistrationService,
    GetSignInPolicyService getSignInPolicyService,
    SignInContinuation continuation) : PageModel
{
    /// <summary>
    ///     The message for a link that does not work.
    /// </summary>
    public const string InvalidLinkMessage = "This link does not work anymore. It may have expired or been used already. Register again to get a new one.";

    /// <summary>
    ///     The message when an account with the address exists. Only someone who received the link sees it.
    /// </summary>
    public const string AlreadyRegisteredMessage = "An account with this email address exists already. Sign in with it instead.";

    /// <summary>
    ///     The message when the account waits for approval.
    /// </summary>
    public const string PendingApprovalMessage = "Your account was created and is waiting for approval by an administrator. We will email you once you can sign in.";

    /// <summary>
    ///     The message when something changed at the same time.
    /// </summary>
    public const string ConflictMessage = "Something changed at the same time, so nothing was saved. Please try again.";

    /// <summary>
    ///     The one-time token from the link. Kept in the form, so it is sent again with the password.
    /// </summary>
    [BindProperty(SupportsGet = true, Name = RegistrationLink.TokenParameter)]
    [StringLength(EmailTokenRedeemer.MaxTokenLength)]
    public string? Token { get; set; }

    /// <summary>
    ///     The password, if the sign-in policy uses passwords. Never shown again on the page.
    /// </summary>
    [BindProperty]
    [StringLength(PasswordPolicy.MaxLength)]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }

    /// <summary>
    ///     The password again, against typing errors. Never shown again on the page.
    /// </summary>
    [BindProperty]
    [StringLength(PasswordPolicy.MaxLength)]
    [DataType(DataType.Password)]
    public string? ConfirmPassword { get; set; }

    /// <summary>
    ///     The Email of the registration, or null if the link does not work and no form is shown.
    /// </summary>
    public string? Email { get; private set; }

    /// <summary>
    ///     Whether the person chooses a password.
    /// </summary>
    public bool OffersPassword { get; private set; } = true;

    /// <summary>
    ///     How the confirmation ended, or null while the form is shown.
    /// </summary>
    public ConfirmRegistrationStatus? Status { get; private set; }

    /// <summary>
    ///     The error to show, or null.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    ///     Shows the form if the link works.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The page, or 404 Not Found if registration is not available.</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!await requestRegistrationService.IsAvailableAsync(cancellationToken))
        {
            return NotFound();
        }

        return await ShowFormAsync(null, cancellationToken);
    }

    /// <summary>
    ///     Uses up the link, creates the account and signs the person in, or shows that it waits for approval.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A redirect, or the page with the outcome or an error, or 404 Not Found if registration is not available.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!await requestRegistrationService.IsAvailableAsync(cancellationToken))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return await ShowFormAsync(ModelState.Values.SelectMany(entry => entry.Errors).First().ErrorMessage, cancellationToken);
        }

        OffersPassword = (await getSignInPolicyService.ExecuteAsync(cancellationToken)).PasswordEnabled;

        if (OffersPassword && string.IsNullOrEmpty(NewPassword))
        {
            return await ShowFormAsync("Enter a password.", cancellationToken);
        }

        if (OffersPassword && !string.Equals(NewPassword, ConfirmPassword, StringComparison.Ordinal))
        {
            return await ShowFormAsync("The passwords do not match.", cancellationToken);
        }

        ConfirmRegistrationResult result;

        try
        {
            result = await confirmRegistrationService.ExecuteAsync(Token, OffersPassword ? NewPassword : null, cancellationToken);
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
        Status = result.Status;

        switch (result.Status)
        {
            case ConfirmRegistrationStatus.Created:
                return await continuation.ContinueAsync(this, result.SignIn!, SafeReturnUrl(result.ReturnUrl), cancellationToken)
                    ?? FinishedWith(InvalidLinkMessage);
            case ConfirmRegistrationStatus.PendingApproval:
                return Page();
            case ConfirmRegistrationStatus.AlreadyRegistered:
                return FinishedWith(AlreadyRegisteredMessage);
            default:
                return FinishedWith(InvalidLinkMessage);
        }
    }

    private PageResult FinishedWith(string message)
    {
        ErrorMessage = message;
        Email = null;

        return Page();
    }

    private string SafeReturnUrl(string? returnUrl)
        => !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : AccountModel.PagePath;

    // Invalid input and conflicts do not use up the link, so the form stays as long as the link works.
    private async Task<IActionResult> ShowFormAsync(string? error, CancellationToken cancellationToken)
    {
        OffersPassword = (await getSignInPolicyService.ExecuteAsync(cancellationToken)).PasswordEnabled;
        Email = (await confirmRegistrationService.GetPendingAsync(Token, cancellationToken))?.Email;
        ErrorMessage = Email is null ? InvalidLinkMessage : error;

        ClearInput();

        return Page();
    }

    // The input helpers prefer the posted values, so they are removed from the ModelState as well.
    private void ClearInput()
    {
        NewPassword = null;
        ConfirmPassword = null;
        ModelState.Clear();
    }
}
