// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;
using System.Globalization;

using Authora.Api.RateLimiting;
using Authora.Core.Application.Email;
using Authora.Core.Application.Registration;
using Authora.Core.Application.Registration.Request;
using Authora.Core.Domain.Entities;
using UserEntity = Authora.Core.Domain.Entities.User;
using Authora.Core.Domain.Exceptions;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Authora.Api.Pages.Account;

/// <summary>
///     The page where a person creates their own account ("Create an account"). It only sends a link to the address;
///     the account is created once the link is opened, see <see cref="RegisterConfirmModel"/>.
/// </summary>
/// <remarks>
///     Answers every address the same way, so it does not reveal whether an account exists: an address that has one
///     gets an email that says so instead of the link. Not found while registration is off or email delivery is not
///     configured.
/// </remarks>
/// <param name="requestRegistrationService">The Service to queue the registration.</param>
/// <param name="options">The registration settings with the lifetime of the link.</param>
[EnableRateLimiting(RateLimitPolicies.Registration)]
public sealed class RegisterModel(
    RequestRegistrationService requestRegistrationService,
    IOptions<RegistrationOptions> options) : PageModel
{
    /// <summary>
    ///     The confirmation after a request, the same whether or not an account has the address.
    /// </summary>
    public const string SentMessage = "Check your email. We sent a message to this address with the next step.";

    /// <summary>
    ///     The address entered.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter your email address.")]
    [StringLength(UserEntity.EmailMaxLength)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    ///     The First Name entered.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter your first name.")]
    [StringLength(UserEntity.NameMaxLength)]
    public string FirstName { get; set; } = string.Empty;

    /// <summary>
    ///     The Last Name entered.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter your last name.")]
    [StringLength(UserEntity.NameMaxLength)]
    public string LastName { get; set; } = string.Empty;

    /// <summary>
    ///     The local URL to continue at once the account is created, e.g. the pending authorization request. Other URLs
    ///     are ignored, so the page is not an open redirect.
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    /// <summary>
    ///     Whether the request was just sent.
    /// </summary>
    public bool Sent { get; private set; }

    /// <summary>
    ///     The error to show, or null.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    ///     How long a link works, for the page, e.g. <c>24 hours</c>.
    /// </summary>
    public string LinkLifetime => EmailFormat.Duration(options.Value.LinkLifetime, CultureInfo.CurrentUICulture.Name);

    /// <summary>
    ///     The sign-in page, with the way back to the <see cref="ReturnUrl"/>.
    /// </summary>
    public string SignInUrl => SafeReturnUrl is { } returnUrl
        ? $"{RegistrationLink.SignInPath}?returnUrl={Uri.EscapeDataString(returnUrl)}"
        : RegistrationLink.SignInPath;

    private string? SafeReturnUrl => !string.IsNullOrEmpty(ReturnUrl)
        && ReturnUrl.Length <= PendingRegistration.ReturnUrlMaxLength
        && Url.IsLocalUrl(ReturnUrl)
            ? ReturnUrl
            : null;

    /// <summary>
    ///     Shows the form.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The page, or 404 Not Found if registration is not available.</returns>
    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        return await requestRegistrationService.IsAvailableAsync(cancellationToken) ? Page() : NotFound();
    }

    /// <summary>
    ///     Queues the registration, so a link or a notice is sent in the background, and shows the same confirmation
    ///     either way.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The page with the confirmation or an error, or 404 Not Found if registration is not available.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!await requestRegistrationService.IsAvailableAsync(cancellationToken))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            ErrorMessage = ModelState.Values.SelectMany(entry => entry.Errors).First().ErrorMessage;

            return Page();
        }

        try
        {
            // In the language of this page; the account keeps it.
            await requestRegistrationService.ExecuteAsync(Email, FirstName, LastName, SafeReturnUrl, CultureInfo.CurrentUICulture.Name, cancellationToken);
        }
        catch (DomainValidationException exception)
        {
            // Only about the input, never about accounts.
            ErrorMessage = exception.Reason;

            return Page();
        }

        Sent = true;

        return Page();
    }
}
