// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the signing keys.</param>
public sealed class SigningKeyRepository(AuthoraContext context) : ISigningKeyRepository
{
    /// <inheritdoc/>
    public async Task<ITransaction> BeginKeyChangeAsync(CancellationToken cancellationToken = default)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            // Released on commit or rollback, so a failed run cannot keep it.
            await context.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock({AdvisoryLockKeys.SigningKeys})",
                cancellationToken);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }

        return new EfTransaction(transaction);
    }

    /// <inheritdoc/>
    public async Task<ITransaction?> TryBeginKeyChangeAsync(CancellationToken cancellationToken = default)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var acquired = await context.Database
                .SqlQuery<bool>($"SELECT pg_try_advisory_xact_lock({AdvisoryLockKeys.SigningKeys}) AS \"Value\"")
                .SingleAsync(cancellationToken);

            if (acquired)
            {
                return new EfTransaction(transaction);
            }
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }

        await transaction.DisposeAsync();

        return null;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ManagedSigningKey>> GetKeys(bool includeRemoved, CancellationToken cancellationToken = default)
    {
        return await context.SigningKeys
            .Where(key => includeRemoved || key.RemovedAt == null)
            .OrderBy(key => key.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public void AddKey(ManagedSigningKey key)
    {
        ArgumentNullException.ThrowIfNull(key);

        context.SigningKeys.Add(key);
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }
}
