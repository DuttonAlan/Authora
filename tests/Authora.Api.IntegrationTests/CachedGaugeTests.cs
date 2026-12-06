// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Telemetry;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the gauges read from the database in the background: nothing before the first read, the cached value for
///     a minute, a single read for overlapping collections, and recovery after a failed read.
/// </summary>
public sealed class CachedGaugeTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly ServiceProvider _services = new ServiceCollection().BuildServiceProvider();

    private readonly MutableTimeProvider _clock = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));

    private int _reads;

    [Fact]
    public async Task FirstCollection_ReportsNothing_ThenTheReadValue()
    {
        var gauge = Create((_, _) => Task.FromResult(42L));

        Assert.Empty(gauge.Observe());

        Assert.Equal(42, await WaitForValueAsync(gauge));
        Assert.Equal(1, Volatile.Read(ref _reads));
    }

    [Fact]
    public async Task Value_IsCachedForTheRefreshInterval()
    {
        var value = 1L;
        var gauge = Create((_, _) => Task.FromResult(Interlocked.Read(ref value)));
        gauge.Observe();
        Assert.Equal(1, await WaitForValueAsync(gauge));

        Interlocked.Exchange(ref value, 2);
        _clock.Advance(AuthoraMetrics.GaugeRefreshInterval - TimeSpan.FromSeconds(1));

        // Still fresh: no read is started, the cached value is reported.
        Assert.Equal(1, Assert.Single(gauge.Observe()).Value);
        Assert.Equal(1, Volatile.Read(ref _reads));

        _clock.Advance(TimeSpan.FromSeconds(1));

        // Stale: the old value is reported while the new one is read.
        Assert.Equal(1, Assert.Single(gauge.Observe()).Value);
        Assert.Equal(2, await WaitForValueAsync(gauge, expected: 2));
        Assert.Equal(2, Volatile.Read(ref _reads));
    }

    [Fact]
    public async Task OverlappingCollections_StartASingleRead()
    {
        var release = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gauge = Create((_, _) => release.Task);

        for (var i = 0; i < 5; i++)
        {
            Assert.Empty(gauge.Observe());
        }

        await WaitUntilAsync(() => Volatile.Read(ref _reads) == 1);
        release.SetResult(7);

        Assert.Equal(7, await WaitForValueAsync(gauge));
        Assert.Equal(1, Volatile.Read(ref _reads));
    }

    [Fact]
    public async Task FailedRead_ReportsNothing_UntilALaterReadSucceeds()
    {
        var fail = 1;
        var gauge = Create((_, _) => Volatile.Read(ref fail) == 1
            ? Task.FromException<long>(new InvalidOperationException("The database is unavailable."))
            : Task.FromResult(5L));

        Assert.Empty(gauge.Observe());
        await WaitUntilAsync(() => Volatile.Read(ref _reads) == 1);

        // The failed read counts as a read: no new one within the interval.
        Volatile.Write(ref fail, 0);
        Assert.Empty(gauge.Observe());
        Assert.Equal(1, Volatile.Read(ref _reads));

        _clock.Advance(AuthoraMetrics.GaugeRefreshInterval);

        Assert.Equal(5, await WaitForValueAsync(gauge));
        Assert.Equal(2, Volatile.Read(ref _reads));
    }

    [Fact]
    public async Task FailedRead_AfterASuccessfulOne_ReportsNothing()
    {
        var fail = 0;
        var gauge = Create((_, _) => Volatile.Read(ref fail) == 1
            ? Task.FromException<long>(new InvalidOperationException("The database is unavailable."))
            : Task.FromResult(3L));
        gauge.Observe();
        Assert.Equal(3, await WaitForValueAsync(gauge));

        Volatile.Write(ref fail, 1);
        _clock.Advance(AuthoraMetrics.GaugeRefreshInterval);

        // The stale value is reported while it is read again, but not once that read failed.
        Assert.Equal(3, Assert.Single(gauge.Observe()).Value);
        await WaitUntilAsync(() => !gauge.Observe().Any());
        Assert.Equal(2, Volatile.Read(ref _reads));
    }

    public void Dispose()
    {
        _services.Dispose();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);

        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    private static async Task<long> WaitForValueAsync(AuthoraMetrics.CachedGauge gauge, long? expected = null)
    {
        long? value = null;

        await WaitUntilAsync(() =>
        {
            value = gauge.Observe().Select(measurement => (long?)measurement.Value).SingleOrDefault();

            return value is not null && (expected is null || value == expected);
        });

        return value!.Value;
    }

    private AuthoraMetrics.CachedGauge Create(Func<DateTime, CancellationToken, Task<long>> read)
    {
        return new AuthoraMetrics.CachedGauge(
            _services.GetRequiredService<IServiceScopeFactory>(),
            _clock,
            NullLogger.Instance,
            "test.gauge",
            (_, now, cancellationToken) =>
            {
                // Counted after the read has started, so a test that waits for the count sees what it returned.
                var result = read(now, cancellationToken);
                Interlocked.Increment(ref _reads);

                return result;
            });
    }

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private long _ticks = now.UtcTicks;

        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(Interlocked.Read(ref _ticks), TimeSpan.Zero);
        }

        public void Advance(TimeSpan by)
        {
            Interlocked.Add(ref _ticks, by.Ticks);
        }
    }
}
