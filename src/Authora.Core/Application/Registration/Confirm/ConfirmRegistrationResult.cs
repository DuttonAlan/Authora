// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Account.SignIn;

namespace Authora.Core.Application.Registration.Confirm;

/// <summary>
///     How a confirmation of a self-registration ended.
/// </summary>
public enum ConfirmRegistrationStatus
{
    /// <summary>
    ///     The link is unknown, expired or used. Nothing was created.
    /// </summary>
    InvalidLink,

    /// <summary>
    ///     A User has the Email already, e.g. created meanwhile. Nothing was created, and the link is used up.
    /// </summary>
    AlreadyRegistered,

    /// <summary>
    ///     The User was created and waits for approval by an administrator. Nobody is signed in.
    /// </summary>
    PendingApproval,

    /// <summary>
    ///     The User was created, and the sign-in continues, see <see cref="ConfirmRegistrationResult.SignIn"/>.
    /// </summary>
    Created
}

/// <summary>
///     The result of a confirmation of a self-registration.
/// </summary>
/// <param name="Status">How it ended.</param>
/// <param name="SignIn">The sign-in of the new User, if <see cref="ConfirmRegistrationStatus.Created"/>.</param>
/// <param name="ReturnUrl">The local URL stored with the registration, or null.</param>
public sealed record ConfirmRegistrationResult(ConfirmRegistrationStatus Status, SignInResult? SignIn = null, string? ReturnUrl = null)
{
    /// <summary>
    ///     The result for a link that does not work.
    /// </summary>
    public static readonly ConfirmRegistrationResult InvalidLink = new(ConfirmRegistrationStatus.InvalidLink);
}
