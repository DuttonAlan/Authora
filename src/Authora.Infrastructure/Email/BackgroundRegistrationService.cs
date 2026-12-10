// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Registration.Request;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Authora.Infrastructure.Email;

/// <summary>
///     Handles the requests of the <see cref="BackgroundRegistrationQueue"/> one after another with
///     <see cref="ProcessRegistrationRequestService"/>. A failed request is logged and not retried.
/// </summary>
/// <remarks>
///     Works like <see cref="BackgroundPasswordResetService"/>: when the server stops, the queue is closed and the
///     requests already in it are still handled, until the shutdown timeout of the host passes; the rest is lost.
///     The emails are sent directly through the email sender, not through <see cref="BackgroundEmailQueue"/>.
/// </remarks>
/// <param name="queue">The queue to read.</param>
/// <param name="scopeFactory">Creates a scope with its own DbContext per request.</param>
/// <param name="logger">The Logger to record failed requests.</param>
public sealed class BackgroundRegistrationService(
    BackgroundRegistrationQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<BackgroundRegistrationService> logger) : BackgroundService
{
    // Cancelled when the shutdown timeout passes, not when stopping starts, so the queue is handled meanwhile.
    private readonly CancellationTokenSource _abort = new();

    private int _disposed;

    /// <inheritdoc/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        var queued = queue.Reader.Count;

        if (queued > 0)
        {
            logger.DrainingRegistrations(queued);
        }

        queue.Close();

        // Waits until ExecuteAsync has handled the queue or the shutdown timeout passed.
        await base.StopAsync(cancellationToken);

        // The timeout passed first: give up on the request in progress and the rest of the queue.
        if (ExecuteTask is { IsCompleted: false })
        {
            try
            {
                await _abort.CancelAsync();
            }
            catch (ObjectDisposedException)
            {
                // The host gave up waiting at the same timeout and disposed the service meanwhile; Dispose cancelled it.
            }
        }
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        // The loop ignores the stopping token, so a worker disposed without a completed StopAsync must be ended here,
        // before it uses services that are disposed along with it.
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _abort.Cancel();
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
                logger.QueuedRegistrationsDropped(queue.Reader.Count);
            }
        }
    }

    private async Task ProcessAsync(QueuedRegistrationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<ProcessRegistrationRequestService>();

            await service.ExecuteAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed request, e.g. while the database is unavailable, must not stop the processing of the others.
            logger.QueuedRegistrationFailed(exception);
        }
    }
}
