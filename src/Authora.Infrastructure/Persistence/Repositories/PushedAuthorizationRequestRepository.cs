// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the pushed authorization requests.</param>
public sealed class PushedAuthorizationRequestRepository(AuthoraContext context) : IPushedAuthorizationRequestRepository
{
    /// <inheritdoc/>
    public async Task CreatePushedAuthorizationRequest(PushedAuthorizationRequest request, CancellationToken cancellationToken = default)
    {
        context.PushedAuthorizationRequests.Add(request);
        await context.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<PushedAuthorizationRequest?> GetPushedAuthorizationRequestByHash(SecretHash requestUriHash, CancellationToken cancellationToken = default)
    {
        return await context.PushedAuthorizationRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(request => request.RequestUriHash == requestUriHash, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task StartInteraction(Guid id, DateTime now, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        await context.PushedAuthorizationRequests
            .Where(request => request.Id == id
                && request.InteractionStartedAt == null
                && request.ConsumedAt == null
                && request.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(request => request.InteractionStartedAt, now)
                    .SetProperty(request => request.ExpiresAt, expiresAt),
                cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> TryConsume(Guid id, DateTime now, CancellationToken cancellationToken = default)
    {
        // A single UPDATE ... WHERE "ConsumedAt" IS NULL: the database lets exactly one concurrent request win.
        var updated = await context.PushedAuthorizationRequests
            .Where(request => request.Id == id && request.ConsumedAt == null && request.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(request => request.ConsumedAt, now), cancellationToken);

        return updated == 1;
    }

    /// <inheritdoc/>
    public async Task<ITransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (context.Database.CurrentTransaction is not null)
        {
            return JoinedTransaction.Instance;
        }

        return new EfTransaction(await context.Database.BeginTransactionAsync(cancellationToken));
    }
}
