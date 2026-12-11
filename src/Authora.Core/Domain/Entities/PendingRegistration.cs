// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Represents a self-registration that waits for the person to open the link sent to their Email. The User is only
///     created then, so an unconfirmed registration neither shows up as a User nor takes the Email.
/// </summary>
/// <remarks>
///     Only the hash of the one-time token of the link is stored. Several requests for the same Email can exist; the
///     first one confirmed creates the User and removes the others.
/// </remarks>
public sealed class PendingRegistration
{
    /// <summary>
    ///     Maximum length of <see cref="ReturnUrl"/>. A longer one is not kept, and the person continues to their account.
    /// </summary>
    public const int ReturnUrlMaxLength = 4096;

    /// <summary>
    ///     Upper limit of the lifetime of a request.
    /// </summary>
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromDays(7);

    private PendingRegistration()
    {
    }

    /// <summary>
    ///     Id of the request.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Hash of the one-time token of the link.
    /// </summary>
    public SecretHash TokenHash { get; private set; } = null!;

    /// <summary>
    ///     The Email as entered, trimmed.
    /// </summary>
    public string Email { get; private set; } = null!;

    /// <summary>
    ///     The Email normalized like <see cref="User.NormalizedEmail"/>.
    /// </summary>
    public string NormalizedEmail { get; private set; } = null!;

    /// <summary>
    ///     The First Name, trimmed.
    /// </summary>
    public string FirstName { get; private set; } = null!;

    /// <summary>
    ///     The Last Name, trimmed.
    /// </summary>
    public string LastName { get; private set; } = null!;

    /// <summary>
    ///     The local URL to continue at after the registration, e.g. the pending authorization request, or null.
    /// </summary>
    public string? ReturnUrl { get; private set; }

    /// <summary>
    ///     The language of the registration page, e.g. <c>de</c>: the confirmation email is written in it, and the User
    ///     created from the request keeps it as their <see cref="User.Locale"/>. Null for the default language.
    /// </summary>
    public string? Locale { get; private set; }

    /// <summary>
    ///     When the request was made, in UTC.
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>
    ///     When the link stops working, in UTC.
    /// </summary>
    public DateTime ExpiresAt { get; private set; }

    /// <summary>
    ///     Creates a request. The Email and the Names follow the rules of a <see cref="User"/>.
    /// </summary>
    /// <param name="tokenHash">Hash of the one-time token of the link.</param>
    /// <param name="email">The Email.</param>
    /// <param name="firstName">The First Name.</param>
    /// <param name="lastName">The Last Name.</param>
    /// <param name="returnUrl">A local URL to continue at afterwards, already checked by the caller, or null.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="lifetime">How long the link works.</param>
    /// <param name="locale">The language of the registration page, or null.</param>
    /// <returns>The request.</returns>
    /// <exception cref="Exceptions.DomainValidationException">Thrown when the Email, a Name or the language is not valid.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="now"/> is not in UTC or the lifetime is out of range.</exception>
    public static PendingRegistration Create(
        SecretHash tokenHash,
        string email,
        string firstName,
        string lastName,
        string? returnUrl,
        DateTime now,
        TimeSpan lifetime,
        string? locale = null)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);
        UtcGuard.EnsureUtc(now);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(lifetime, MaxLifetime);

        // The same rules as for the User created from it later.
        var user = User.CreateWithoutPassword(email, firstName, lastName);

        return new PendingRegistration
        {
            TokenHash = tokenHash,
            Email = user.Email,
            NormalizedEmail = user.NormalizedEmail,
            FirstName = user.FirstName,
            LastName = user.LastName,
            ReturnUrl = returnUrl is { Length: > 0 and <= ReturnUrlMaxLength } ? returnUrl : null,
            Locale = User.NormalizeLocale(locale),
            CreatedAt = now,
            ExpiresAt = now + lifetime
        };
    }

    /// <summary>
    ///     Checks whether the link stopped working.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns><see langword="true"/> if it expired.</returns>
    public bool IsExpired(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        return ExpiresAt <= now;
    }
}
