// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Webhooks;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Infrastructure.Webhooks;

/// <summary>
///     Runs the <see cref="WebhookFanOut"/> and the <see cref="WebhookDeliverer"/> every <see cref="WebhookOptions.PollInterval"/>,
///     batch after batch until nothing is left. Runs on every instance; the claims keep them from handling the same rows.
/// </summary>
/// <param name="scopeFactory">Creates a scope with its own DbContext per batch.</param>
/// <param name="options">The poll interval and batch size.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="logger">The Logger to record failed runs.</param>
public sealed class WebhookDeliveryService(
    IServiceScopeFactory scopeFactory,
    IOptions<WebhookOptions> options,
    TimeProvider timeProvider,
    ILogger<WebhookDeliveryService> logger) : BackgroundService
{
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollInterval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                // Events first, so the deliveries they produce are due in the same run.
                int handled;

                do
                {
                    await using var scope = scopeFactory.CreateAsyncScope();

                    handled = await scope.ServiceProvider.GetRequiredService<WebhookFanOut>().FanOutDueAsync(stoppingToken);
                }
                while (handled == options.Value.BatchSize);

                int claimed;

                do
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var deliverer = scope.ServiceProvider.GetRequiredService<WebhookDeliverer>();

                    claimed = await deliverer.DeliverDueAsync(timeProvider.GetUtcNow().UtcDateTime, stoppingToken);
                }
                while (claimed == options.Value.BatchSize);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A failed run, e.g. while the database is unavailable, must not stop the host. Claimed deliveries are
                // taken over again once their claim ended.
                logger.DeliveryFailed(exception);
            }
        }
    }
}
