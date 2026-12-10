// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Threading.Channels;

using Authora.Core.Abstractions;
using Authora.Core.Application.Registration.Request;

using Microsoft.Extensions.Logging;

namespace Authora.Infrastructure.Email;

/// <summary>
///     Keeps self-registrations in memory until <see cref="BackgroundRegistrationService"/> handles them.
/// </summary>
/// <param name="logger">The Logger to record a full queue.</param>
public sealed class BackgroundRegistrationQueue(ILogger<BackgroundRegistrationQueue> logger) : IRegistrationRequestQueue
{
    /// <summary>
    ///     How many requests the queue holds at most. Further requests are dropped, before anything is stored or
    ///     counted for them, until the processing catches up.
    /// </summary>
    public const int Capacity = 1_000;

    private readonly Channel<QueuedRegistrationRequest> _channel = Channel.CreateBounded<QueuedRegistrationRequest>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });

    private volatile bool _closed;

    /// <summary>
    ///     The queued requests, read by the processing.
    /// </summary>
    internal ChannelReader<QueuedRegistrationRequest> Reader => _channel.Reader;

    /// <inheritdoc/>
    public bool TryEnqueue(QueuedRegistrationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // With FullMode.Wait, TryWrite returns false instead of waiting when the queue is full.
        if (_channel.Writer.TryWrite(request))
        {
            return true;
        }

        if (_closed)
        {
            logger.RegistrationQueueClosed();
        }
        else
        {
            logger.RegistrationQueueFull(Capacity);
        }

        return false;
    }

    /// <summary>
    ///     Accepts no further requests, so the processing ends once it has handled the queued ones. Called when the
    ///     server stops.
    /// </summary>
    internal void Close()
    {
        _closed = true;
        _channel.Writer.TryComplete();
    }
}
