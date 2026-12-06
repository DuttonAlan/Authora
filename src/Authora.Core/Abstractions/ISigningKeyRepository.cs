// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Loads and saves the signing keys Authora manages itself (<see cref="ManagedSigningKey"/>).
/// </summary>
public interface ISigningKeyRepository
{
    /// <summary>
    ///     Starts a transaction that holds the lock of the key set until it is committed or disposed, so only one
    ///     instance changes the keys at a time.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The transaction. Disposing it without <see cref="ITransaction.CommitAsync"/> rolls it back.</returns>
    public Task<ITransaction> BeginKeyChangeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Like <see cref="BeginKeyChangeAsync"/>, but does not wait if another instance holds the lock.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The transaction, or <see langword="null"/> if the lock is held by another instance.</returns>
    public Task<ITransaction?> TryBeginKeyChangeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the keys, tracked for changes, oldest first.
    /// </summary>
    /// <param name="includeRemoved">Whether keys that are no longer published are included.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The keys.</returns>
    public Task<IReadOnlyList<ManagedSigningKey>> GetKeys(bool includeRemoved, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Adds a new key. It is saved with <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="key">The key.</param>
    public void AddKey(ManagedSigningKey key);

    /// <summary>
    ///     Saves all changes.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes are saved.</returns>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
