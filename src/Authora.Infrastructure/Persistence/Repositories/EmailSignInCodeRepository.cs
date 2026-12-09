// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the codes.</param>
public sealed class EmailSignInCodeRepository(AuthoraContext context) : IEmailSignInCodeRepository
{
    /// <inheritdoc/>
    public async Task<ITransaction> BeginIssueAsync(Guid lockId, CancellationToken cancellationToken = default)
    {
        return await context.BeginLockedTransactionAsync(
            AdvisoryLockKeys.EmailSignInCodes,
            TransactionExtensions.LockKey([lockId]),
            cancellationToken);
    }

    /// <inheritdoc/>
    public async Task CreateCode(EmailSignInCode code, CancellationToken cancellationToken = default)
    {
        context.EmailSignInCodes.Add(code);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<EmailSignInCode?> FindByTokenHash(SecretHash tokenHash, CancellationToken cancellationToken = default)
    {
        return await context.EmailSignInCodes
            .AsNoTracking()
            .FirstOrDefaultAsync(code => code.TokenHash == tokenHash, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<int> CountSentSince(Guid userId, bool isKnownBrowser, DateTime since, CancellationToken cancellationToken = default)
    {
        return await context.EmailSignInCodes
            .CountAsync(
                code => code.UserId == userId && code.IsKnownBrowser == isKnownBrowser && code.CreatedAt > since,
                cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> TryCountAttempt(Guid id, DateTime now, CancellationToken cancellationToken = default)
    {
        // A single UPDATE with the limit in its WHERE clause, so concurrent attempts are all counted.
        var updated = await context.EmailSignInCodes
            .Where(code => code.Id == id
                && code.ConsumedAt == null
                && code.ExpiresAt > now
                && code.Attempts < EmailSignInCode.MaxAttempts)
            .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.Attempts, code => code.Attempts + 1), cancellationToken);

        return updated == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> TryConsume(Guid id, DateTime now, CancellationToken cancellationToken = default)
    {
        // A single UPDATE ... WHERE "ConsumedAt" IS NULL: the database lets exactly one concurrent request win.
        var updated = await context.EmailSignInCodes
            .Where(code => code.Id == id && code.ConsumedAt == null && code.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(code => code.ConsumedAt, now), cancellationToken);

        return updated == 1;
    }
}
