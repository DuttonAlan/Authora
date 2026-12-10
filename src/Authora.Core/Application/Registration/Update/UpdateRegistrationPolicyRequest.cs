// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

namespace Authora.Core.Application.Registration.Update;

/// <summary>
///     Represents the request to change whether people can create their own account. Both settings are replaced, so
///     both are required.
/// </summary>
/// <param name="Enabled" example="true">Whether people can create their own account on the sign-in pages. Needs email delivery.</param>
/// <param name="RequireApproval" example="false">Whether a new account cannot sign in until an administrator approves it.</param>
public sealed record UpdateRegistrationPolicyRequest(
    [Required] bool? Enabled,
    [Required] bool? RequireApproval);
