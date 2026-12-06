// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Oidc;
using Authora.Core.Application.SigningKeys.Maintain;
using Authora.Infrastructure.Persistence;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Infrastructure.Security;

/// <summary>
///     Maintains the signing keys Authora manages itself and loads them again, at startup and every
///     <see cref="OidcOptions.KeyReloadInterval"/> on every instance.
/// </summary>
/// <remarks>
///     There is no leader instance: the maintenance runs under the advisory lock <see cref="AdvisoryLockKeys.SigningKeys"/>,
///     and an instance that finds it held skips its run, because the holder does the same work. At startup it waits for
///     the lock instead, so the first key exists before the instance serves a request, and a failure stops the start.
/// </remarks>
/// <param name="provider">The provider of the keys, loaded after each run.</param>
/// <param name="scopeFactory">Creates a scope with its own DbContext for each run.</param>
/// <param name="options">The interval.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="logger">The Logger to record failed runs.</param>
public sealed class AutomaticSigningKeyService(
    DatabaseSigningKeyProvider provider,
    IServiceScopeFactory scopeFactory,
    IOptions<OidcOptions> options,
    TimeProvider timeProvider,
    ILogger<AutomaticSigningKeyService> logger) : BackgroundService
{
    /// <inheritdoc/>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await MaintainAsync(timeProvider.GetUtcNow().UtcDateTime, waitForLock: true, cancellationToken);

        // The current time again, read by the load: a revocation may have happened meanwhile.
        await provider.ReloadAsync(cancellationToken);

        await base.StartAsync(cancellationToken);
    }

    /// <summary>
    ///     Maintains the keys and loads them again, like a scheduled run, both for the point in time
    ///     <paramref name="now"/>. For tests that simulate a point in time.
    /// </summary>
    /// <param name="now">The point in time (UTC) of the run.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the run.</param>
    /// <returns>A Task that completes once the run is done. Failures are logged and reported by the health check.</returns>
    public Task RunOnceAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        return RunAsync(now, now, cancellationToken);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.KeyReloadInterval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            // The load reads the current time itself, after the maintenance: a time read before it could predate a
            // revocation the load already sees, and then no key would sign.
            await RunAsync(timeProvider.GetUtcNow().UtcDateTime, null, stoppingToken);
        }
    }

    private async Task RunAsync(DateTime now, DateTime? reloadAt, CancellationToken cancellationToken)
    {
        try
        {
            if (!await MaintainAsync(now, waitForLock: false, cancellationToken))
            {
                logger.SigningKeyMaintenanceSkipped();
            }

            provider.MaintenanceFailure = null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            provider.MaintenanceFailure = exception.Message;
            logger.SigningKeyMaintenanceFailed(exception);
        }

        try
        {
            await (reloadAt is { } at
                ? provider.ReloadAsync(at, cancellationToken)
                : provider.ReloadAsync(cancellationToken));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.SigningKeysLoadFailed(exception);
        }
    }

    private async Task<bool> MaintainAsync(DateTime now, bool waitForLock, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<MaintainSigningKeysService>()
            .ExecuteAsync(now, waitForLock, cancellationToken);
    }
}
