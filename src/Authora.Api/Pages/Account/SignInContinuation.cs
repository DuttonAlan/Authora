// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Api.Authentication;
using Authora.Core.Application.Account;
using Authora.Core.Application.Account.SignOut;
using SignInResult = Authora.Core.Application.Account.SignIn.SignInResult;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace Authora.Api.Pages.Account;

/// <summary>
///     Continues in the browser after a step of a sign-in, the same way on every page that signs Users in.
/// </summary>
/// <param name="signOutService">Ends the previous Session of the browser.</param>
/// <param name="options">The sign-in settings with the lifetimes of the cookies.</param>
public sealed class SignInContinuation(SignOutService signOutService, IOptions<SignInOptions> options)
{
    /// <summary>
    ///     Sets the cookies and goes to the next step, or to the return URL once the User is signed in.
    /// </summary>
    /// <param name="page">The current page.</param>
    /// <param name="result">The result of the step.</param>
    /// <param name="returnUrl">A local URL to continue at.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The redirect, or null if the step failed.</returns>
    public async Task<IActionResult?> ContinueAsync(PageModel page, SignInResult result, string returnUrl, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(result);

        var query = $"?returnUrl={Uri.EscapeDataString(returnUrl)}";

        // No Session yet: the browser keeps its current Session, if any, until the last step is complete.
        if (result.EmailCodeToken is { } emailCodeToken)
        {
            EmailCodeCookie.Append(page.Response, emailCodeToken, options.Value.EmailCodeLifetime);

            return page.LocalRedirect(EmailCodeModel.PagePath + query);
        }

        if (result.IsPending)
        {
            EmailCodeCookie.Delete(page.Response);
            PendingSignInCookie.Append(page.Response, result.ChallengeToken!, options.Value.PendingSignInLifetime);

            return page.LocalRedirect(SecondFactorModel.PagePath + query);
        }

        if (!result.Succeeded)
        {
            return null;
        }

        // A new Session token on every sign-in: the Session of the previous User of this browser ends,
        // and a token an attacker planted in the browser before the sign-in is never upgraded.
        await signOutService.ExecuteAsync(SessionCookie.Read(page.Request), cancellationToken);
        SessionCookie.Append(page.Response, result.SessionToken!);
        PendingSignInCookie.Delete(page.Response);
        EmailCodeCookie.Delete(page.Response);

        // Multi-factor authentication is required: set up the factor first, then continue.
        return page.LocalRedirect(result.MustEnrollSecondFactor ? AuthenticatorModel.PagePath + query : returnUrl);
    }
}
