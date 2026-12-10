// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Represents a repository for the <see cref="RegistrationPolicy"/>.
/// </summary>
public interface IRegistrationPolicyRepository
{
    /// <summary>
    ///     Gets the policy that applies now, read from the database every time, so a change takes effect at once on
    ///     every instance.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The saved policy, or the default one.</returns>
    public Task<RegistrationPolicy> GetCurrent(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the policy to change it. Without a saved one, the default policy is added.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The tracked policy.</returns>
    public Task<RegistrationPolicy> GetForUpdate(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves the changes.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes are saved.</returns>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
