// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.SignInPolicies.Update;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.SignInPolicies.Preview;

/// <summary>
///     The Service to see what a change of the sign-in policy would do, without saving it.
/// </summary>
/// <param name="policyRepository">The repository of the policy.</param>
/// <param name="emailSender">Tells whether codes can be sent by email.</param>
public sealed class PreviewSignInPolicyService(ISignInPolicyRepository policyRepository, IEmailSender emailSender)
{
    /// <summary>
    ///     Counts the Users who could not sign in under the requested policy.
    /// </summary>
    /// <param name="request">The requested policy.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The effect.</returns>
    /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when the settings contradict each other.</exception>
    public async Task<PreviewSignInPolicyResponse> ExecuteAsync(UpdateSignInPolicyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var policy = SignInPolicy.CreateDefault();
        request.ApplyTo(policy);

        return new PreviewSignInPolicyResponse(
            await policyRepository.CountUsersWithoutSignIn(policy, emailSender.IsEnabled, cancellationToken));
    }
}

/// <summary>
///     Represents what a change of the sign-in policy would do.
/// </summary>
/// <param name="UsersWithoutSignIn" example="3">Number of Users who could not sign in and would need a setup link. Pending invitations do not count.</param>
public sealed record PreviewSignInPolicyResponse(int UsersWithoutSignIn);
