// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Mfa;

namespace Authora.Core.Application.SignInPolicies;

/// <summary>
///     Decides whether a User needs multi-factor authentication: because the sign-in policy requires it for everyone, or
///     because <see cref="MfaOptions.RequireForAdministrators"/> is on and the User holds a Permission.
/// </summary>
/// <param name="policyRepository">The repository of the policy.</param>
/// <param name="administratorMfaPolicy">The requirement for administrators.</param>
public sealed class SecondStepPolicy(ISignInPolicyRepository policyRepository, AdministratorMfaPolicy administratorMfaPolicy)
{
    /// <summary>
    ///     Checks whether a User needs multi-factor authentication.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if it is required.</returns>
    public async Task<bool> IsRequiredAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await IsRequiredForEveryoneAsync(cancellationToken)
            || await administratorMfaPolicy.IsRequiredAsync(userId, cancellationToken);
    }

    /// <summary>
    ///     Checks whether the sign-in policy requires multi-factor authentication for everyone.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if it is required.</returns>
    public async Task<bool> IsRequiredForEveryoneAsync(CancellationToken cancellationToken = default)
        => (await policyRepository.GetCurrent(cancellationToken)).RequireMfa;
}
