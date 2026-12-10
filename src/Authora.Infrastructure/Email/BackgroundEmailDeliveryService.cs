// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Email;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Authora.Infrastructure.Email;

/// <summary>
///     Sends the emails of the <see cref="BackgroundEmailQueue"/> one after another through the
///     <see cref="IEmailSender"/>. A failed email is logged and not retried.
/// </summary>
/// <remarks>
///     When the server stops, the queue is closed and the emails already in it are still sent, until the shutdown
///     timeout of the host (<c>HostOptions.ShutdownTimeout</c>) passes; the rest is lost, because the queue is kept only
///     in memory. The host stops the web server before this service, so requests in progress can still queue their
///     emails. Disposing the service without a completed <see cref="StopAsync"/> abandons the queue at once.
/// </remarks>
/// <param name="queue">The queue to read.</param>
/// <param name="emailSender">Sends the emails.</param>
/// <param name="logger">The Logger to record failed emails.</param>
public sealed class BackgroundEmailDeliveryService(
    BackgroundEmailQueue queue,
    IEmailSender emailSender,
    ILogger<BackgroundEmailDeliveryService> logger) : BackgroundService
{
    // Cancelled when the shutdown timeout passes, not when stopping starts, so the queue is sent meanwhile.
    private readonly CancellationTokenSource _abort = new();

    private int _disposed;

    /// <inheritdoc/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        var queued = queue.Reader.Count;

        if (queued > 0)
        {
            logger.DrainingEmails(queued);
        }

        queue.Close();

        // Waits until ExecuteAsync has sent the queue or the shutdown timeout passed.
        await base.StopAsync(cancellationToken);

        // The timeout passed first: give up on the email in progress and the rest of the queue.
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
            await foreach (var message in queue.Reader.ReadAllAsync(_abort.Token))
            {
                await SendAsync(message, _abort.Token);
            }
        }
        catch (OperationCanceledException) when (_abort.IsCancellationRequested)
        {
            if (queue.Reader.Count > 0)
            {
                logger.QueuedEmailsDropped(queue.Reader.Count);
            }
        }
    }

    private async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await emailSender.SendAsync(message, cancellationToken);
        }
        catch (EmailDeliveryException exception)
        {
            logger.QueuedEmailFailed(message.Subject, exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            // Email delivery is not configured. Callers check IEmailSender.IsEnabled first, so this is not expected.
            logger.QueuedEmailFailed(message.Subject, exception.Message);
        }
    }
}
