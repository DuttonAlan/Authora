// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Api.Authentication;
using Authora.Core.Application.Account.Profile;
using Authora.Core.Application.Account.RequestEmailVerification;
using Authora.Core.Application.Exceptions;
using DomainUser = Authora.Core.Domain.Entities.User;
using Authora.Core.Domain.Exceptions;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Authora.Api.Pages.Account;

/// <summary>
///     The account page of a signed-in User: their name, which they change here, and their Email, which they change at
///     <see cref="ChangeEmailModel"/>. Users who are not signed in are sent to the sign-in page first.
/// </summary>
/// <param name="getProfileService">The Service to load the name and Email of the User.</param>
/// <param name="updateProfileService">The Service to change the name of the User.</param>
/// <param name="requestEmailVerificationService">Tells whether the page offers a new email verification link.</param>
[Authorize]
public sealed class AccountModel(
    GetProfileService getProfileService,
    UpdateProfileService updateProfileService,
    RequestEmailVerificationService requestEmailVerificationService) : PageModel
{
    /// <summary>
    ///     Path of the page.
    /// </summary>
    public const string PagePath = "/account";

    /// <summary>
    ///     The message after the name was saved.
    /// </summary>
    public const string SavedMessage = "Your name was saved.";

    /// <summary>
    ///     The message when the User was changed at the same time, e.g. in another tab.
    /// </summary>
    public const string ConflictMessage = "Your account was changed at the same time. Please try again.";

    /// <summary>
    ///     The new First Name.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter your first name.")]
    [StringLength(DomainUser.NameMaxLength, ErrorMessage = "The first name must not be longer than {1} characters.")]
    public string FirstName { get; set; } = string.Empty;

    /// <summary>
    ///     The new Last Name.
    /// </summary>
    [BindProperty]
    [Required(ErrorMessage = "Enter your last name.")]
    [StringLength(DomainUser.NameMaxLength, ErrorMessage = "The last name must not be longer than {1} characters.")]
    public string LastName { get; set; } = string.Empty;

    /// <summary>
    ///     The profile of the User as it is stored.
    /// </summary>
    public ProfileResponse Profile { get; private set; } = null!;

    /// <summary>
    ///     Whether the User may ask for a new link to confirm their Email.
    /// </summary>
    public bool CanRequestEmailVerification { get; private set; }

    /// <summary>
    ///     The confirmation to show, or null.
    /// </summary>
    public string? StatusMessage { get; private set; }

    /// <summary>
    ///     The error to show, or null.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    ///     Shows the name and Email of the User.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the page is loaded.</returns>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);

        FirstName = Profile.FirstName;
        LastName = Profile.LastName;
    }

    /// <summary>
    ///     Saves the name of the User.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The page with a confirmation or an error.</returns>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            try
            {
                if (await updateProfileService.ExecuteAsync(GetUserId(), new UpdateProfileRequest(FirstName, LastName), cancellationToken))
                {
                    StatusMessage = SavedMessage;
                }
            }
            catch (DomainValidationException exception)
            {
                ErrorMessage = exception.Message;
            }
            catch (ConflictException)
            {
                ErrorMessage = ConflictMessage;
            }
        }
        else
        {
            ErrorMessage = ModelState.Values.SelectMany(entry => entry.Errors).First().ErrorMessage;
        }

        await LoadAsync(cancellationToken);

        // After a save, show the names as stored (trimmed); after an error, what the User typed.
        if (ErrorMessage is null)
        {
            ModelState.Clear();
            FirstName = Profile.FirstName;
            LastName = Profile.LastName;
        }

        return Page();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var userId = GetUserId();

        Profile = await getProfileService.ExecuteAsync(userId, cancellationToken);
        CanRequestEmailVerification = await requestEmailVerificationService.CanRequestAsync(userId, cancellationToken);
    }

    // Always set by SessionAuthenticationHandler, the only scheme that signs Users in here.
    private Guid GetUserId() => Guid.Parse(User.FindFirst(SessionClaimTypes.Subject)!.Value);
}
