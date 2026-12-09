// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Exceptions;

namespace Authora.Core.Application.SignInPolicies;

/// <summary>
///     Keeps the last enabled identity provider if Users can sign in only through providers.
/// </summary>
/// <param name="policyRepository">The repository of the policy.</param>
public sealed class ProviderRemovalGuard(ISignInPolicyRepository policyRepository)
{
    /// <summary>
    ///     Refuses to disable or delete a provider that is the only way to sign in. Call it under the lock of
    ///     <see cref="IUserRepository.BeginPrivilegeChangeAsync"/>, which a change of the policy holds as well.
    /// </summary>
    /// <param name="providerId">Id of the provider.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ConflictException">Thrown when nobody could sign in afterwards.</exception>
    public async Task EnsureNotLastMethodAsync(Guid providerId, CancellationToken cancellationToken = default)
    {
        if (!(await policyRepository.GetCurrent(cancellationToken)).HasOwnMethod
            && !await policyRepository.HasEnabledProvider(providerId, cancellationToken))
        {
            throw new ConflictException(
                "The identity provider is the only way to sign in. Turn on another one in the sign-in settings first.");
        }
    }
}
