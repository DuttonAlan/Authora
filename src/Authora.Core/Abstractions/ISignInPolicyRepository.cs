// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Represents a repository for the <see cref="SignInPolicy"/> and the questions about Users that depend on it.
/// </summary>
public interface ISignInPolicyRepository
{
    /// <summary>
    ///     Gets the policy that applies now, read from the database every time, so a change takes effect at once on
    ///     every instance.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The saved policy, or the default one.</returns>
    public Task<SignInPolicy> GetCurrent(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the policy to change it. Without a saved one, the default policy is added.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The tracked policy.</returns>
    public Task<SignInPolicy> GetForUpdate(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Checks whether an external identity provider is enabled.
    /// </summary>
    /// <param name="exceptProviderId">A provider that does not count, e.g. because it is being disabled.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if there is one.</returns>
    public Task<bool> HasEnabledProvider(Guid? exceptProviderId = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Checks whether a User has a way to sign in under a policy.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="policy">The policy.</param>
    /// <param name="emailEnabled">Whether emails can be sent.</param>
    /// <param name="exceptPasskeyId">A passkey that does not count, e.g. because it is being removed.</param>
    /// <param name="exceptIdentityId">A linked account that does not count.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the User can sign in.</returns>
    public Task<bool> CanUserSignIn(
        Guid userId,
        SignInPolicy policy,
        bool emailEnabled,
        Guid? exceptPasskeyId = null,
        Guid? exceptIdentityId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///     Counts the Users who have no way to sign in under a policy. Deactivated and deleted Users and those who have
    ///     not accepted their invitation yet do not count.
    /// </summary>
    /// <param name="policy">The policy.</param>
    /// <param name="emailEnabled">Whether emails can be sent.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The number of Users.</returns>
    public Task<int> CountUsersWithoutSignIn(SignInPolicy policy, bool emailEnabled, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves the changes.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes are saved.</returns>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
