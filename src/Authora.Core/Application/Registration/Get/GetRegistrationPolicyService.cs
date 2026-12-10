// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Core.Application.Registration.Get;

/// <summary>
///     The Service to get the registration policy.
/// </summary>
/// <param name="policyRepository">The repository of the policy.</param>
/// <param name="emailSender">Tells whether email delivery is configured, which registration needs.</param>
public sealed class GetRegistrationPolicyService(IRegistrationPolicyRepository policyRepository, IEmailSender emailSender)
{
    /// <summary>
    ///     Gets the policy that applies now.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The policy.</returns>
    public async Task<RegistrationPolicyResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var policy = await policyRepository.GetCurrent(cancellationToken);

        return new RegistrationPolicyResponse(policy.Enabled, policy.RequireApproval, emailSender.IsEnabled, policy.ModifiedAt);
    }
}

/// <summary>
///     Represents whether people can create their own account.
/// </summary>
/// <param name="Enabled" example="false">Whether people can create their own account on the sign-in pages.</param>
/// <param name="RequireApproval" example="false">Whether a new account cannot sign in until an administrator approves it.</param>
/// <param name="EmailEnabled" example="true">Whether email delivery is configured, which registration needs. Without it, registration is not offered, even when enabled.</param>
/// <param name="ModifiedAt">When the policy was last changed, in UTC, or null.</param>
public sealed record RegistrationPolicyResponse(bool Enabled, bool RequireApproval, bool EmailEnabled, DateTime? ModifiedAt)
{
    /// <summary>
    ///     Whether the sign-in pages offer registration now: it is enabled and emails can be sent.
    /// </summary>
    internal bool IsAvailable => Enabled && EmailEnabled;
}
