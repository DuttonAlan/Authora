// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Appearance;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks that a load of the Branding that read the database before a change cannot store the old Branding after
///     the change cleared the cache.
/// </summary>
public sealed class BrandingCacheTests
{
    [Fact]
    public async Task LoadThatReadBeforeInvalidate_DoesNotStoreTheOldBranding()
    {
        var repository = new GatedBrandingRepository();
        await using var services = new ServiceCollection()
            .AddScoped<IBrandingRepository>(_ => repository)
            .BuildServiceProvider();
        using var cache = new BrandingCache(services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System);

        // A request starts loading and reads the old Branding.
        var running = cache.GetAsync(TestContext.Current.CancellationToken);
        await repository.FirstReadStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        // Meanwhile an administrator saves a change, which clears the cache.
        repository.Current = Named("New");
        cache.Invalidate();

        // The load finishes only now, with what it read before the change.
        repository.ReleaseFirstRead.SetResult();
        Assert.Equal("Old", (await running).ProductName);

        // The next request must not get the old Branding from the cache.
        Assert.Equal("New", (await cache.GetAsync(TestContext.Current.CancellationToken)).ProductName);
        Assert.Equal(2, repository.Reads);
    }

    private static Branding Named(string productName)
    {
        var branding = Branding.CreateDefault();
        branding.SetProductName(productName);

        return branding;
    }

    /// <summary>
    ///     Returns the old Branding to the first read, and only once the test lets it finish.
    /// </summary>
    private sealed class GatedBrandingRepository : IBrandingRepository
    {
        public TaskCompletionSource FirstReadStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ReleaseFirstRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Branding Current { get; set; } = Named("Old");

        public int Reads { get; private set; }

        public async Task<Branding?> GetBrandingAsNoTracking(CancellationToken cancellationToken = default)
        {
            Reads++;

            if (Reads == 1)
            {
                var read = Current;
                FirstReadStarted.SetResult();
                await ReleaseFirstRead.Task.WaitAsync(cancellationToken);

                return read;
            }

            return Current;
        }

        public Task<Branding?> GetBranding(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public void AddBranding(Branding branding) => throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
