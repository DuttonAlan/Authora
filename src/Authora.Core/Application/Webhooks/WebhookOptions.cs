// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     Settings of the webhooks that receive audit events, bound from the section <see cref="SectionName"/>.
/// </summary>
public sealed class WebhookOptions
{
    /// <summary>
    ///     The configuration section of the settings.
    /// </summary>
    public const string SectionName = "Authora:Webhooks";

    /// <summary>
    ///     Smallest allowed <see cref="Timeout"/>.
    /// </summary>
    public static readonly TimeSpan MinTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    ///     Largest allowed <see cref="Timeout"/>.
    /// </summary>
    public static readonly TimeSpan MaxTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    ///     Largest allowed <see cref="MaxAttempts"/>.
    /// </summary>
    public const int MaxMaxAttempts = 50;

    /// <summary>
    ///     Smallest allowed <see cref="MaxAge"/>.
    /// </summary>
    public static readonly TimeSpan MinMaxAge = TimeSpan.FromMinutes(1);

    /// <summary>
    ///     Largest allowed <see cref="MaxAge"/>.
    /// </summary>
    public static readonly TimeSpan MaxMaxAge = TimeSpan.FromDays(7);

    /// <summary>
    ///     Smallest allowed <see cref="PollInterval"/>.
    /// </summary>
    public static readonly TimeSpan MinPollInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    ///     Largest allowed <see cref="PollInterval"/>.
    /// </summary>
    public static readonly TimeSpan MaxPollInterval = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     Largest allowed <see cref="BatchSize"/>.
    /// </summary>
    public const int MaxBatchSize = 100;

    /// <summary>
    ///     Largest allowed <see cref="MaxConsecutiveFailures"/>.
    /// </summary>
    public const int MaxMaxConsecutiveFailures = 1000;

    /// <summary>
    ///     Delay before the first retry. It doubles with every further failure, up to <see cref="MaxRetryDelay"/>.
    /// </summary>
    public static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     Longest delay between two attempts.
    /// </summary>
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromHours(1);

    /// <summary>
    ///     Whether webhook URLs may use plain HTTP. Defaults to <see langword="false"/>. Only for development; Authora
    ///     does not start with it outside the environment <c>Development</c>.
    /// </summary>
    public bool AllowHttp { get; set; }

    /// <summary>
    ///     Whether events may be sent to loopback, private, link-local and other non-public addresses, e.g. a SIEM
    ///     inside the network. Defaults to <see langword="false"/>, so whoever manages webhooks cannot make Authora send
    ///     requests into its network. Checked on the addresses a host name resolves to when Authora connects.
    /// </summary>
    public bool AllowPrivateNetworks { get; set; }

    /// <summary>
    ///     How long a delivery may take before it counts as failed. Defaults to 5 seconds, between
    ///     <see cref="MinTimeout"/> and <see cref="MaxTimeout"/>.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    ///     How many attempts of a delivery are made before Authora gives up. Defaults to 10, between 1 and
    ///     <see cref="MaxMaxAttempts"/>.
    /// </summary>
    public int MaxAttempts { get; set; } = 10;

    /// <summary>
    ///     How long after an event was queued for delivery it is still attempted; afterwards Authora gives up, even with
    ///     attempts left. Defaults to 1 day, between <see cref="MinMaxAge"/> and <see cref="MaxMaxAge"/>.
    /// </summary>
    public TimeSpan MaxAge { get; set; } = TimeSpan.FromDays(1);

    /// <summary>
    ///     How often each instance looks for events to fan out and deliveries that are due. Defaults to 5 seconds, between
    ///     <see cref="MinPollInterval"/> and <see cref="MaxPollInterval"/>.
    /// </summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    ///     How many events or deliveries an instance handles per batch. Defaults to 20, between 1 and <see cref="MaxBatchSize"/>.
    /// </summary>
    public int BatchSize { get; set; } = 20;

    /// <summary>
    ///     After this many deliveries in a row were given up, the webhook is disabled, so a dead receiver does not fill
    ///     the outbox. Defaults to 50, between 1 and <see cref="MaxMaxConsecutiveFailures"/>.
    /// </summary>
    public int MaxConsecutiveFailures { get; set; } = 50;

    /// <summary>
    ///     How long an instance holds the deliveries it claimed. Another instance takes them over afterwards, e.g. if the
    ///     first one stopped while sending.
    /// </summary>
    public TimeSpan ClaimDuration => Timeout + TimeSpan.FromMinutes(1);

    /// <summary>
    ///     The delay before the next attempt after a failure.
    /// </summary>
    /// <param name="attempts">The number of failed attempts so far, including the one that just failed.</param>
    /// <returns><see cref="InitialRetryDelay"/>, doubled for every earlier failure, at most <see cref="MaxRetryDelay"/>.</returns>
    public static TimeSpan GetRetryDelay(int attempts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempts, 1);

        var factor = 1L << Math.Min(attempts - 1, 12);
        var delay = InitialRetryDelay * factor;

        return delay < MaxRetryDelay ? delay : MaxRetryDelay;
    }
}
