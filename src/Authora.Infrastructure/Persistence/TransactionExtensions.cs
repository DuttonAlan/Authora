// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence;

/// <summary>
///     Begins the transactions and takes the advisory locks of the repositories.
/// </summary>
internal static class TransactionExtensions
{
    /// <summary>
    ///     Begins a transaction, or joins the one of the caller, whose owner then commits it.
    /// </summary>
    /// <param name="context">The DbContext of the request.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The transaction.</returns>
    public static async Task<ITransaction> BeginOrJoinTransactionAsync(this AuthoraContext context, CancellationToken cancellationToken)
    {
        return context.Database.CurrentTransaction is null
            ? new EfTransaction(await context.Database.BeginTransactionAsync(cancellationToken))
            : JoinedTransaction.Instance;
    }

    /// <summary>
    ///     Like <see cref="BeginOrJoinTransactionAsync"/>, and waits for an advisory lock that is held until the
    ///     transaction ends.
    /// </summary>
    /// <param name="context">The DbContext of the request.</param>
    /// <param name="lockClass">What is locked, see <see cref="AdvisoryLockKeys"/>.</param>
    /// <param name="key">The resource that is locked, see <see cref="LockKey"/>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The transaction that holds the lock.</returns>
    public static async Task<ITransaction> BeginLockedTransactionAsync(
        this AuthoraContext context,
        int lockClass,
        int key,
        CancellationToken cancellationToken)
    {
        var transaction = await context.BeginOrJoinTransactionAsync(cancellationToken);

        try
        {
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({lockClass}, {key})", cancellationToken);
        }
        catch
        {
            await transaction.DisposeAsync();

            throw;
        }

        return transaction;
    }

    /// <summary>
    ///     Computes the second key of an advisory lock. Two resources that share a key only wait for each other briefly.
    /// </summary>
    /// <param name="ids">The Ids of the locked resource.</param>
    /// <param name="seed">The start value, to tell apart locks on the same Ids.</param>
    /// <returns>The key, the same in every instance.</returns>
    public static int LockKey(ReadOnlySpan<Guid> ids, int seed = 17)
    {
        Span<byte> bytes = stackalloc byte[16];
        var key = seed;

        foreach (var id in ids)
        {
            id.TryWriteBytes(bytes);

            for (var offset = 0; offset < bytes.Length; offset += sizeof(int))
            {
                key = (key * 31) ^ BitConverter.ToInt32(bytes[offset..]);
            }
        }

        return key;
    }
}
