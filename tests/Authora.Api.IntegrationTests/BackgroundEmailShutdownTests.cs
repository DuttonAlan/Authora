// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Email;
using Authora.Infrastructure.Email;

using Microsoft.Extensions.Logging.Abstractions;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks that the background email delivery sends the queued emails when the server stops, within the shutdown
///     timeout, and accepts no new ones afterwards.
/// </summary>
public sealed class BackgroundEmailShutdownTests
{
    [Fact]
    public async Task Stop_SendsTheQueuedEmailsFirst()
    {
        var queue = new BackgroundEmailQueue(NullLogger<BackgroundEmailQueue>.Instance);
        var sender = new GatedEmailSender();
        using var service = new BackgroundEmailDeliveryService(queue, sender, NullLogger<BackgroundEmailDeliveryService>.Instance);

        await service.StartAsync(TestContext.Current.CancellationToken);

        Assert.True(queue.TryEnqueue(Message("first")));
        Assert.True(queue.TryEnqueue(Message("second")));
        Assert.True(queue.TryEnqueue(Message("third")));

        // The delivery waits in the first email while the server begins to stop.
        await sender.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var stop = service.StopAsync(CancellationToken.None);

        Assert.False(queue.TryEnqueue(Message("too late")));
        Assert.False(stop.IsCompleted);

        sender.Release.SetResult();
        await stop.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(["first", "second", "third"], sender.Sent);
    }

    [Fact]
    public async Task Stop_GivesUpWhenTheShutdownTimeoutPasses()
    {
        var queue = new BackgroundEmailQueue(NullLogger<BackgroundEmailQueue>.Instance);
        var sender = new GatedEmailSender();
        using var service = new BackgroundEmailDeliveryService(queue, sender, NullLogger<BackgroundEmailDeliveryService>.Instance);

        await service.StartAsync(TestContext.Current.CancellationToken);

        Assert.True(queue.TryEnqueue(Message("first")));
        Assert.True(queue.TryEnqueue(Message("second")));
        await sender.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // The mail server never answers; the host's shutdown timeout ends the wait.
        using var shutdownTimeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await service.StopAsync(shutdownTimeout.Token).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // The email in progress is cancelled, the queued one is not sent.
        await sender.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Empty(sender.Sent);
    }

    private static EmailMessage Message(string subject) => new("user@example.com", null, subject, "text", "<p>html</p>");

    // Holds the delivery in the first email until the test releases it.
    private sealed class GatedEmailSender : IEmailSender
    {
        private readonly List<string> _sent = [];

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsEnabled => true;

        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<string> Sent
        {
            get
            {
                lock (_sent)
                {
                    return [.. _sent];
                }
            }
        }

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();

            try
            {
                await Release.Task.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Cancelled.TrySetResult();
                throw;
            }

            lock (_sent)
            {
                _sent.Add(message.Subject);
            }
        }
    }
}
