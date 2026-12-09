// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Api.Authentication;
using Authora.Api.RateLimiting;
using Authora.Core.Abstractions;
using Authora.Core.Application.Account.ChangeEmail;
using Authora.Core.Application.Account.SignInMethods;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Users.SetPassword;
using DomainUser = Authora.Core.Domain.Entities.User;
using Authora.Core.Domain.Exceptions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Authora.Api.Pages.Account;

/// <summary>
///     The page where a signed-in User changes their own Email after entering their password. Users who are not signed
///     in are sent to the sign-in page first.
/// </summary>
/// <remarks>
///     The password is checked like a sign-in: it shares the rate limit of the sign-in page and counts towards the
///     lockout. A User without a password is sent to set one first.
/// </remarks>
/// <param name="changeEmailService">The Service to check the password and set the new Email.</param>
/// <param name="getSignInMethodsService">The Service to tell whether the User has a password.</param>
/// <param name="emailSender">Tells whether a link to confirm the new address is sent.</param>
[Authorize]
[EnableRateLimiting(RateLimitPolicies.SignIn)]
public sealed class ChangeEmailModel(
    ChangeEmailService changeEmailService,
    GetSignInMethodsService getSignInMethodsService,
    IEmailSender emailSender) : PageModel
{
    /// <summary>
    ///     Path of the page.
    /// </summary>
    public const string PagePath = "/account/email";

    /// <summary>
    ///     The message for a wrong current password.
    /// </summary>
    public const string WrongPasswordMessage = "The password is incorrect.";

    /// <summary>
    ///     The message while the User is locked out.
    /// </summary>
    public const string LockedOutMessage = "Too many incorrect passwords. Try again later.";

    /// <summary>
    ///     The message when another User has the address.
    /// </summary>
    public const string EmailTakenMessage = "This email address is already used by another account.";

    /// <summary>
    ///     The message when the address is the current one.
    /// </summary>
    public const string UnchangedMessage = "This is already your email address.";

    /// <summary>
    ///     The message when the User was changed at the same time, e.g. in another tab.
    /// </summary>
    public const string ConflictMessage = "Your account was changed at the same time, or the address was just taken. Please try again.";

    /// <summary>
    ///     The new Email.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter the new email address.")]
    [StringLength(DomainUser.EmailMaxLength, ErrorMessage = "The email address must not be longer than {1} characters.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string NewEmail { get; set; } = string.Empty;

    /// <summary>
    ///     The password the User has now. Never shown again on the page.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter your password.")]
    [StringLength(PasswordPolicy.MaxLength)]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = string.Empty;

    /// <summary>
    ///     The error to show, or null.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    ///     Whether the Email has just been changed.
    /// </summary>
    public bool Changed { get; private set; }

    /// <summary>
    ///     Whether the link to confirm the new address was not sent, because the User got too many in the last hour.
    /// </summary>
    public bool LinkHeldBack { get; private set; }

    /// <summary>
    ///     Whether the User confirms the change with their password, or with a recent sign-in.
    /// </summary>
    public bool ConfirmsWithPassword { get; private set; } = true;

    /// <summary>
    ///     Whether Authora sends emails, and so a link to confirm the new address.
    /// </summary>
    public bool SendsEmail => emailSender.IsEnabled;

    /// <summary>
    ///     The Email of the signed-in User.
    /// </summary>
    public string? SignedInEmail => User.FindFirst(SessionClaimTypes.Email)?.Value;

    /// <summary>
    ///     Shows the form.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the page is loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        ConfirmsWithPassword = (await getSignInMethodsService.ExecuteAsync(User.GetUserId(), cancellationToken)).ConfirmsWithPassword;
    }

    /// <summary>
    ///     Checks the password and sets the new Email.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The page with a confirmation or an error, or the sign-in page if the Session ended.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        ConfirmsWithPassword = (await getSignInMethodsService.ExecuteAsync(User.GetUserId(), cancellationToken)).ConfirmsWithPassword;

        if (!ConfirmsWithPassword)
        {
            // There is no password to enter; the service checks the Session instead.
            ModelState.Remove(nameof(CurrentPassword));
        }

        if (!ModelState.IsValid)
        {
            return Failed(ModelState.Values.SelectMany(entry => entry.Errors).First().ErrorMessage);
        }

        var sessionId = User.GetSessionId();

        ChangeEmailResult result;

        try
        {
            result = await changeEmailService.ExecuteAsync(
                User.GetUserId(),
                sessionId,
                new ChangeEmailRequest(NewEmail, CurrentPassword),
                cancellationToken);
        }
        catch (DomainValidationException exception)
        {
            return Failed(exception.Message);
        }
        catch (ConflictException)
        {
            return Failed(ConflictMessage);
        }

        switch (result)
        {
            case ChangeEmailResult.Changed:
            case ChangeEmailResult.ChangedWithoutLink:
                CurrentPassword = string.Empty;
                NewEmail = NewEmail.Trim();
                Changed = true;
                LinkHeldBack = result == ChangeEmailResult.ChangedWithoutLink;

                return Page();

            case ChangeEmailResult.Unchanged:
                return Failed(UnchangedMessage);

            case ChangeEmailResult.WrongPassword:
                return Failed(WrongPasswordMessage);

            case ChangeEmailResult.LockedOut:
                return Failed(LockedOutMessage);

            case ChangeEmailResult.EmailTaken:
                return Failed(EmailTakenMessage);

            case ChangeEmailResult.StepUpRequired:
                return LocalRedirect($"{StepUpModel.PagePath}?returnUrl={Uri.EscapeDataString(PagePath)}");

            default:
                // The Session ended in the meantime, or the last sign-in was too long ago: sign in again.
                return Challenge();
        }
    }

    private PageResult Failed(string message)
    {
        // The password is never sent back to the browser.
        CurrentPassword = string.Empty;
        ErrorMessage = message;

        return Page();
    }
}
