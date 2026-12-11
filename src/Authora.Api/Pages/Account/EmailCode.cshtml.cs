// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;
using System.Globalization;

using Authora.Api.Authentication;
using Authora.Api.RateLimiting;
using Authora.Core.Application.Account;
using Authora.Core.Application.Account.EmailCode;
using Authora.Core.Application.Email;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Authora.Api.Pages.Account;

/// <summary>
///     The page to enter a code sent by email, instead of a password or after it.
/// </summary>
/// <param name="completeEmailCodeService">The Service to check the code.</param>
/// <param name="continuation">Continues the sign-in in the browser.</param>
/// <param name="options">The sign-in settings with the lifetime of the code.</param>
[EnableRateLimiting(RateLimitPolicies.SignIn)]
public sealed class EmailCodeModel(
    CompleteEmailCodeService completeEmailCodeService,
    SignInContinuation continuation,
    IOptions<SignInOptions> options) : PageModel
{
    /// <summary>
    ///     Path of the page.
    /// </summary>
    public const string PagePath = "/account/email-code";

    /// <summary>
    ///     Shown when the code no longer works.
    /// </summary>
    public const string ExpiredMessage = "The code has expired, was used already or was entered incorrectly too often. Please sign in again.";

    /// <summary>
    ///     Shown when the code is wrong.
    /// </summary>
    public const string WrongCodeMessage = "The code is incorrect.";

    /// <summary>
    ///     The entered code.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter the code.")]
    [StringLength(32, ErrorMessage = WrongCodeMessage)]
    public string Code { get; set; } = string.Empty;

    /// <summary>
    ///     The local URL to continue at.
    /// </summary>
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    /// <summary>
    ///     The code the browser waits for, or null if there is none.
    /// </summary>
    public OpenEmailCodeResponse? Open { get; private set; }

    /// <summary>
    ///     The error to show, or null.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    ///     How long the code works.
    /// </summary>
    public string Lifetime => EmailFormat.Duration(options.Value.EmailCodeLifetime, CultureInfo.CurrentUICulture.Name);

    /// <summary>
    ///     The sign-in page with the same return URL.
    /// </summary>
    public string SignInUrl => SafeReturnUrl is null
        ? SessionAuthenticationHandler.SignInPath
        : $"{SessionAuthenticationHandler.SignInPath}?returnUrl={Uri.EscapeDataString(SafeReturnUrl)}";

    private string? SafeReturnUrl => !string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : null;

    /// <summary>
    ///     Shows the form.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The page.</returns>
    public Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) => ShowAsync(null, cancellationToken);

    /// <summary>
    ///     Checks the code and continues the sign-in.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A redirect, or the page with an error.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowAsync(ModelState.Values.SelectMany(entry => entry.Errors).First().ErrorMessage, cancellationToken);
        }

        var result = await completeEmailCodeService.ExecuteAsync(EmailCodeCookie.Read(Request), Code, cancellationToken);

        return result.SignIn is { } signIn
            && await continuation.ContinueAsync(this, signIn, SafeReturnUrl ?? SessionAuthenticationHandler.SignInPath, cancellationToken) is { } next
                ? next
                : await ShowAsync(WrongCodeMessage, cancellationToken);
    }

    private async Task<IActionResult> ShowAsync(string? error, CancellationToken cancellationToken)
    {
        // The input helpers prefer the posted values, so they are removed from the ModelState as well.
        Code = string.Empty;
        ModelState.Clear();
        ErrorMessage = error;
        Open = await completeEmailCodeService.GetAsync(EmailCodeCookie.Read(Request), cancellationToken);

        if (Open is null)
        {
            EmailCodeCookie.Delete(Response);
        }

        return Page();
    }
}
