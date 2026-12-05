// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Account.RequestPasswordReset;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Authora.Infrastructure.Email;

/// <summary>
///     Handles the requests of the <see cref="BackgroundPasswordResetQueue"/> one after another with
///     <see cref="ProcessPasswordResetRequestService"/>. A failed request is logged and not retried.
/// </summary>
/// <remarks>
///     When the server stops, the queue is closed and the requests already in it are still handled, until the
///     shutdown timeout of the host passes; the rest is lost, because the queue is kept only in memory. Registered
///     after <see cref="BackgroundEmailDeliveryService"/>, so the host stops it first, while the email queue still
///     accepts the links it sends.
/// </remarks>
/// <param name="queue">The queue to read.</param>
/// <param name="scopeFactory">Creates a scope with its own DbContext per request.</param>
/// <param name="logger">The Logger to record failed requests.</param>
public sealed class BackgroundPasswordResetService(
    BackgroundPasswordResetQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<BackgroundPasswordResetService> logger) : BackgroundService
{
    // Cancelled when the shutdown timeout passes, not when stopping starts, so the queue is handled meanwhile.
    private readonly CancellationTokenSource _abort = new();

    /// <inheritdoc/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        var queued = queue.Reader.Count;

        if (queued > 0)
        {
            logger.DrainingPasswordResets(queued);
        }

        queue.Close();

        // Waits until ExecuteAsync has handled the queue or the shutdown timeout passed.
        await base.StopAsync(cancellationToken);

        // The timeout passed first: give up on the request in progress and the rest of the queue.
        if (ExecuteTask is { IsCompleted: false })
        {
            await _abort.CancelAsync();
        }
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        _abort.Dispose();
        base.Dispose();
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The stopping token is not used: the loop ends when the closed queue is empty, see StopAsync.
        try
        {
            await foreach (var request in queue.Reader.ReadAllAsync(_abort.Token))
            {
                await ProcessAsync(request, _abort.Token);
            }
        }
        catch (OperationCanceledException) when (_abort.IsCancellationRequested)
        {
            if (queue.Reader.Count > 0)
            {
                logger.QueuedPasswordResetsDropped(queue.Reader.Count);
            }
        }
    }

    private async Task ProcessAsync(QueuedPasswordResetRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<ProcessPasswordResetRequestService>();

            await service.ExecuteAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed request, e.g. while the database is unavailable, must not stop the processing of the others.
            logger.QueuedPasswordResetFailed(exception);
        }
    }
}
