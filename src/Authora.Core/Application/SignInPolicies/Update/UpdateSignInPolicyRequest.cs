// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.SignInPolicies.Update;

/// <summary>
///     Represents the request to change how Users sign in. All settings are replaced, so all are required.
/// </summary>
/// <param name="PasswordEnabled" example="true">Whether Users sign in with their Email and password.</param>
/// <param name="EmailCodeEnabled" example="false">Whether Users sign in with a code sent to their verified Email.</param>
/// <param name="PasskeyEnabled" example="false">Whether Users sign in with a passkey alone.</param>
/// <param name="RequireMfa" example="false">Whether every User needs multi-factor authentication.</param>
/// <param name="EmailCodeAfterPassword" example="false">Whether Users without a second factor enter a code sent by email after the password.</param>
public sealed record UpdateSignInPolicyRequest(
    [Required] bool? PasswordEnabled,
    [Required] bool? EmailCodeEnabled,
    [Required] bool? PasskeyEnabled,
    [Required] bool? RequireMfa,
    [Required] bool? EmailCodeAfterPassword)
{
    /// <summary>
    ///     Writes the settings into a policy.
    /// </summary>
    /// <param name="policy">The policy to change.</param>
    internal void ApplyTo(SignInPolicy policy)
    {
        policy.Update(
            PasswordEnabled == true,
            EmailCodeEnabled == true,
            PasskeyEnabled == true,
            RequireMfa == true,
            EmailCodeAfterPassword == true);
    }
}
