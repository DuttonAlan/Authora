// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.DependencyInjection;

namespace Authora.Core.Application.Appearance;

/// <summary>
///     Keeps the current Branding in memory, so the pages do not read it from the database on every request.
/// </summary>
/// <remarks>
///     A change through this instance takes effect at once (<see cref="Invalidate"/>); other instances load it after
///     at most <see cref="Lifetime"/>.
/// </remarks>
/// <param name="scopeFactory">Creates a scope for the repository, which lives shorter than this cache.</param>
/// <param name="timeProvider">The current time.</param>
public sealed class BrandingCache(IServiceScopeFactory scopeFactory, TimeProvider timeProvider) : IDisposable
{
    /// <summary>
    ///     How long a loaded Branding is used before it is loaded again.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _loading = new(1, 1);

    private volatile CacheEntry? _entry;

    /// <summary>
    ///     Counts the calls of <see cref="Invalidate"/>, so a load that read the database before a change does not
    ///     store what it read after the change cleared the cache.
    /// </summary>
    private long _generation;

    /// <summary>
    ///     Gets the current Branding, or the defaults if none was saved.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The current Branding.</returns>
    public async Task<BrandingSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        if (TryGetFresh(out var snapshot))
        {
            return snapshot;
        }

        await _loading.WaitAsync(cancellationToken);

        try
        {
            // Another request may have loaded it meanwhile.
            if (TryGetFresh(out snapshot))
            {
                return snapshot;
            }

            // Read before the database: if a change invalidates the cache while this load runs, what it read may be
            // older than the change, so it is returned to this request but not stored.
            var generation = Interlocked.Read(ref _generation);

            await using var scope = scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IBrandingRepository>();
            var branding = await repository.GetBrandingAsNoTracking(cancellationToken) ?? Branding.CreateDefault();

            snapshot = BrandingSnapshot.From(branding);

            if (Interlocked.Read(ref _generation) == generation)
            {
                _entry = new CacheEntry(snapshot, timeProvider.GetUtcNow() + Lifetime);
            }

            return snapshot;
        }
        finally
        {
            _loading.Release();
        }
    }

    /// <summary>
    ///     Forgets the loaded Branding, so the next request loads the changed one.
    /// </summary>
    public void Invalidate()
    {
        // First the generation, then the entry: a load that stored its entry before this line is cleared by it, and
        // one that checks the generation afterwards does not store at all.
        Interlocked.Increment(ref _generation);
        _entry = null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _loading.Dispose();
    }

    private bool TryGetFresh(out BrandingSnapshot snapshot)
    {
        var entry = _entry;

        if (entry is not null && entry.ExpiresAt > timeProvider.GetUtcNow())
        {
            snapshot = entry.Snapshot;
            return true;
        }

        snapshot = null!;
        return false;
    }

    private sealed record CacheEntry(BrandingSnapshot Snapshot, DateTimeOffset ExpiresAt);
}
