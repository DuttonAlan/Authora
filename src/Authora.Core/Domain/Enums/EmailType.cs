// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Enums;

/// <summary>
///     Defines the emails Authora sends. Each has built-in texts that an administrator can override, see
///     <see cref="Entities.EmailTemplate"/>.
/// </summary>
public enum EmailType
{
    /// <summary>
    ///     The link to choose a new password, asked for on the sign-in page or sent by an administrator.
    /// </summary>
    PasswordReset = 0,

    /// <summary>
    ///     The invitation of a new User to choose their password.
    /// </summary>
    Invitation = 1,

    /// <summary>
    ///     The invitation to set up another way to sign in, sent when passwords are off or the account was used before.
    /// </summary>
    InvitationWithoutPassword = 2,

    /// <summary>
    ///     The link to confirm an email address.
    /// </summary>
    EmailVerification = 3,

    /// <summary>
    ///     The notice that the password of an account was changed.
    /// </summary>
    PasswordChanged = 4,

    /// <summary>
    ///     The notice that the password of an account was reset with a link.
    /// </summary>
    PasswordWasReset = 5,

    /// <summary>
    ///     The notice to the previous address that the email address of an account was changed.
    /// </summary>
    EmailChanged = 6,

    /// <summary>
    ///     The code to sign in.
    /// </summary>
    SignInCode = 7,

    /// <summary>
    ///     The link to confirm a self-registration and create the account.
    /// </summary>
    Registration = 8,

    /// <summary>
    ///     The notice to the address of a self-registration that an account with it exists already.
    /// </summary>
    AlreadyRegistered = 9,

    /// <summary>
    ///     The notice that an administrator approved a self-registered account.
    /// </summary>
    AccountApproved = 10
}
