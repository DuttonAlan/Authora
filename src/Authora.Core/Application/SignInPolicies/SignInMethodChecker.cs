// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Core.Application.SignInPolicies;

/// <summary>
///     Checks whether Users keep a way to sign in under the current sign-in policy.
/// </summary>
/// <param name="policyRepository">The repository of the policy.</param>
/// <param name="emailSender">Tells whether codes can be sent by email.</param>
public sealed class SignInMethodChecker(ISignInPolicyRepository policyRepository, IEmailSender emailSender)
{
    /// <summary>
    ///     Checks whether a User has a way to sign in.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="exceptPasskeyId">A passkey that does not count, because it is being removed.</param>
    /// <param name="exceptIdentityId">A linked account that does not count, because it is being removed.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the User can sign in.</returns>
    public async Task<bool> CanSignInAsync(
        Guid userId,
        Guid? exceptPasskeyId = null,
        Guid? exceptIdentityId = null,
        CancellationToken cancellationToken = default)
    {
        return await policyRepository.CanUserSignIn(
            userId,
            await policyRepository.GetCurrent(cancellationToken),
            emailSender.IsEnabled,
            exceptPasskeyId,
            exceptIdentityId,
            cancellationToken);
    }
}
