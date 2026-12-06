// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Text.RegularExpressions;

using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     A URL that receives the audit events that match its filters, signed with a secret (Standard Webhooks).
/// </summary>
/// <remarks>
///     <para>
///         The secret is stored encrypted with Data Protection, not as a hash like the Client Secrets: Authora has to
///         sign with it. It is shown once, when it is created or rotated. After a rotation the previous secret stays
///         valid for <see cref="SecretOverlap"/>, so the receiver can switch without losing events.
///     </para>
///     <para>
///         A webhook is disabled by an administrator, when the receiver answers <c>410 Gone</c>, or after too many
///         consecutive deliveries were given up. Events are not delivered while it is disabled.
///     </para>
/// </remarks>
public sealed class Webhook
{
    /// <summary>
    ///     Maximum length of the Name.
    /// </summary>
    public const int NameMaxLength = 100;

    /// <summary>
    ///     Maximum length of the URL.
    /// </summary>
    public const int UrlMaxLength = 2000;

    /// <summary>
    ///     Maximum number of event type filters.
    /// </summary>
    public const int MaxEventTypes = 50;

    /// <summary>
    ///     Maximum length of an event type filter.
    /// </summary>
    public const int EventTypeMaxLength = 100;

    /// <summary>
    ///     How long the previous secret stays valid after a rotation.
    /// </summary>
    public static readonly TimeSpan SecretOverlap = TimeSpan.FromHours(24);

    private static readonly Regex EventTypePattern = new(@"^[a-z0-9-]+(\.[a-z0-9-]+)*(\.\*)?$", RegexOptions.CultureInvariant);

    /// <summary>
    ///     Used by EF Core to materialize a webhook from the database.
    /// </summary>
    private Webhook()
    {
    }

    /// <summary>
    ///     Id of the webhook.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Name chosen by the administrator.
    /// </summary>
    public string Name { get; private set; } = null!;

    /// <summary>
    ///     The absolute URL that receives the events, HTTPS (HTTP only in Development).
    /// </summary>
    public string Url { get; private set; } = null!;

    /// <summary>
    ///     Event filters: Types such as <c>user.created</c> or areas such as <c>user.*</c>. Empty for all events.
    /// </summary>
    public string[] EventTypes { get; private set; } = [];

    /// <summary>
    ///     Only events with this outcome, or null for both.
    /// </summary>
    public AuditOutcome? Outcome { get; private set; }

    /// <summary>
    ///     The current secret, encrypted with Data Protection.
    /// </summary>
    public string ProtectedSecret { get; private set; } = null!;

    /// <summary>
    ///     The secret before the last rotation, encrypted, or null.
    /// </summary>
    public string? PreviousProtectedSecret { get; private set; }

    /// <summary>
    ///     Point in time (UTC) until which the previous secret is still used for signing, or null.
    /// </summary>
    public DateTime? PreviousSecretExpiresAt { get; private set; }

    /// <summary>
    ///     Whether events are delivered.
    /// </summary>
    public bool IsEnabled { get; private set; }

    /// <summary>
    ///     Why the webhook is disabled, or null while it is enabled.
    /// </summary>
    public WebhookDisableReason? DisabledReason { get; private set; }

    /// <summary>
    ///     Number of deliveries given up in a row. Reset by a delivered event.
    /// </summary>
    public int ConsecutiveGivenUp { get; private set; }

    /// <summary>
    ///     When the webhook was created (UTC).
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>
    ///     Only events that occurred at or after this point (UTC) are delivered: when the webhook was created, or last
    ///     enabled. Events of a disabled period, including ones still queued then, are not delivered after enabling.
    /// </summary>
    public DateTime EventsFrom { get; private set; }

    /// <summary>
    ///     When the webhook was last changed (UTC).
    /// </summary>
    public DateTime UpdatedAt { get; private set; }

    /// <summary>
    ///     Creates an enabled webhook.
    /// </summary>
    /// <param name="name">The Name.</param>
    /// <param name="url">The absolute http or https URL.</param>
    /// <param name="eventTypes">The event filters, or null for all events.</param>
    /// <param name="outcome">The outcome filter, or null for both.</param>
    /// <param name="protectedSecret">The secret, encrypted.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns>The created webhook.</returns>
    /// <exception cref="DomainValidationException">Thrown when a value is invalid.</exception>
    public static Webhook Create(
        string name,
        string? url,
        IEnumerable<string>? eventTypes,
        AuditOutcome? outcome,
        string protectedSecret,
        DateTime now)
    {
        UtcGuard.EnsureUtc(now);
        ArgumentException.ThrowIfNullOrEmpty(protectedSecret);

        var webhook = new Webhook
        {
            ProtectedSecret = protectedSecret,
            IsEnabled = true,
            CreatedAt = now,
            EventsFrom = now
        };

        webhook.Update(name, url, eventTypes, outcome, now);

        return webhook;
    }

    /// <summary>
    ///     Changes the Name, URL, filters, of the webhook. The state and the secret are not changed.
    /// </summary>
    /// <param name="name">The Name.</param>
    /// <param name="url">The absolute http or https URL.</param>
    /// <param name="eventTypes">The event filters, or null for all events.</param>
    /// <param name="outcome">The outcome filter, or null for both.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <exception cref="DomainValidationException">Thrown when a value is invalid.</exception>
    public void Update(string name, string? url, IEnumerable<string>? eventTypes, AuditOutcome? outcome, DateTime now)
    {
        UtcGuard.EnsureUtc(now);
        DomainValidationException.ThrowIfNullOrWhiteSpace(name);

        var trimmedName = name.Trim();

        if (trimmedName.Length > NameMaxLength)
        {
            throw new DomainValidationException($"Name must not be longer than {NameMaxLength} characters.", nameof(name));
        }

        Name = trimmedName;
        Url = ValidateUrl(url);
        EventTypes = NormalizeEventTypes(eventTypes);
        Outcome = outcome;
        UpdatedAt = now;
    }

    /// <summary>
    ///     Enables the webhook. Its failure count starts again, and only events that occur from now on are delivered.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    public void Enable(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        IsEnabled = true;
        DisabledReason = null;
        ConsecutiveGivenUp = 0;
        EventsFrom = now;
        UpdatedAt = now;
    }

    /// <summary>
    ///     Disables the webhook.
    /// </summary>
    /// <param name="reason">Why it is disabled.</param>
    /// <param name="now">The current point in time (UTC).</param>
    public void Disable(WebhookDisableReason reason, DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        IsEnabled = false;
        DisabledReason = reason;
        UpdatedAt = now;
    }

    /// <summary>
    ///     Replaces the secret. The current one is kept for <see cref="SecretOverlap"/>.
    /// </summary>
    /// <param name="newProtectedSecret">The new secret, encrypted.</param>
    /// <param name="now">The current point in time (UTC).</param>
    public void RotateSecret(string newProtectedSecret, DateTime now)
    {
        UtcGuard.EnsureUtc(now);
        ArgumentException.ThrowIfNullOrEmpty(newProtectedSecret);

        PreviousProtectedSecret = ProtectedSecret;
        PreviousSecretExpiresAt = now + SecretOverlap;
        ProtectedSecret = newProtectedSecret;
        UpdatedAt = now;
    }

    /// <summary>
    ///     Records a delivered event: the failures in a row start again.
    /// </summary>
    public void RecordDelivered() => ConsecutiveGivenUp = 0;

    /// <summary>
    ///     Records a delivery that was given up.
    /// </summary>
    public void RecordGivenUp() => ConsecutiveGivenUp++;

    private static string ValidateUrl(string? url)
    {
        DomainValidationException.ThrowIfNullOrWhiteSpace(url);

        var trimmed = url.Trim();

        if (trimmed.Length > UrlMaxLength
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("https" or "http")
            || string.IsNullOrEmpty(uri.Host))
        {
            throw new DomainValidationException(
                $"URL must be an absolute http or https URL of at most {UrlMaxLength} characters.", nameof(url));
        }

        return trimmed;
    }

    private static string[] NormalizeEventTypes(IEnumerable<string>? eventTypes)
    {
        if (eventTypes is null)
        {
            return [];
        }

        var normalized = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var eventType in eventTypes)
        {
            var trimmed = (eventType ?? string.Empty).Trim();

            if (trimmed.Length == 0 || trimmed.Length > EventTypeMaxLength || !EventTypePattern.IsMatch(trimmed))
            {
                throw new DomainValidationException(
                    $"An event type must be a Type such as 'user.created' or an area such as 'user.*', at most {EventTypeMaxLength} characters.",
                    nameof(eventTypes));
            }

            normalized.Add(trimmed);
        }

        if (normalized.Count > MaxEventTypes)
        {
            throw new DomainValidationException($"At most {MaxEventTypes} event types can be filtered.", nameof(eventTypes));
        }

        return [.. normalized];
    }
}
