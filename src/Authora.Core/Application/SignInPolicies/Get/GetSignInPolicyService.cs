// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Core.Application.SignInPolicies.Get;

/// <summary>
///     The Service to get the sign-in policy.
/// </summary>
/// <param name="policyRepository">The repository of the policy.</param>
/// <param name="emailSender">Tells whether codes can be sent by email.</param>
public sealed class GetSignInPolicyService(ISignInPolicyRepository policyRepository, IEmailSender emailSender)
{
    /// <summary>
    ///     Gets the policy that applies now.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The policy.</returns>
    public async Task<SignInPolicyResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var policy = await policyRepository.GetCurrent(cancellationToken);

        return new SignInPolicyResponse(
            policy.PasswordEnabled,
            policy.EmailCodeEnabled,
            policy.PasskeyEnabled,
            policy.RequireMfa,
            policy.EmailCodeAfterPassword,
            emailSender.IsEnabled,
            policy.ModifiedAt);
    }
}

/// <summary>
///     Represents how Users sign in.
/// </summary>
/// <param name="PasswordEnabled" example="true">Whether Users sign in with their Email and password.</param>
/// <param name="EmailCodeEnabled" example="false">Whether Users sign in with a code sent to their verified Email.</param>
/// <param name="PasskeyEnabled" example="false">Whether Users sign in with a passkey alone.</param>
/// <param name="RequireMfa" example="false">Whether every User needs multi-factor authentication.</param>
/// <param name="EmailCodeAfterPassword" example="false">Whether Users without a second factor enter a code sent by email after the password.</param>
/// <param name="EmailEnabled" example="true">Whether email delivery is configured, which codes by email need.</param>
/// <param name="ModifiedAt">When the policy was last changed, in UTC, or null.</param>
public sealed record SignInPolicyResponse(
    bool PasswordEnabled,
    bool EmailCodeEnabled,
    bool PasskeyEnabled,
    bool RequireMfa,
    bool EmailCodeAfterPassword,
    bool EmailEnabled,
    DateTime? ModifiedAt);
