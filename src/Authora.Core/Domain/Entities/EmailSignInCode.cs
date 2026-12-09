// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Represents a short code sent by email to sign in, as the first step or after the password.
/// </summary>
/// <remarks>
///     The code has only six digits, so it works only together with the random token in the cookie of the browser that
///     asked for it: the stored hash covers both, and the number of attempts is limited. If no code is sent, e.g. because
///     no User has the address, an entry without a User is stored, so the browser cannot tell the difference.
/// </remarks>
public sealed class EmailSignInCode
{
    /// <summary>
    ///     Number of digits of a code.
    /// </summary>
    public const int Digits = 6;

    /// <summary>
    ///     How often a code can be tried.
    /// </summary>
    public const int MaxAttempts = 5;

    /// <summary>
    ///     The longest lifetime of a code.
    /// </summary>
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromMinutes(15);

    private EmailSignInCode()
    {
    }

    /// <summary>
    ///     Unique identifier.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Hash of the token in the cookie of the browser.
    /// </summary>
    public SecretHash TokenHash { get; private set; } = null!;

    /// <summary>
    ///     Hash of the token and the code together.
    /// </summary>
    public SecretHash CodeHash { get; private set; } = null!;

    /// <summary>
    ///     The User the code was sent to, or null if none was sent.
    /// </summary>
    public Guid? UserId { get; private set; }

    /// <summary>
    ///     The Security Stamp of the User when the code was sent. The code stops working when it changes.
    /// </summary>
    public Guid? SecurityStamp { get; private set; }

    /// <summary>
    ///     The normalized Email the code was sent to. The code stops working when the User changes it.
    /// </summary>
    public string? NormalizedEmail { get; private set; }

    /// <summary>
    ///     Whether the User entered the correct password before.
    /// </summary>
    public bool IsAfterPassword { get; private set; }

    /// <summary>
    ///     Whether the User signed in before in the browser that asked for the code. Counted separately, so strangers
    ///     cannot use up the codes the User may request.
    /// </summary>
    public bool IsKnownBrowser { get; private set; }

    /// <summary>
    ///     How often a code was tried.
    /// </summary>
    public int Attempts { get; private set; }

    /// <summary>
    ///     Date and time of creation in UTC.
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>
    ///     Date and time in UTC after which the code no longer works.
    /// </summary>
    public DateTime ExpiresAt { get; private set; }

    /// <summary>
    ///     Date and time in UTC when the code was used.
    /// </summary>
    public DateTime? ConsumedAt { get; private set; }

    /// <summary>
    ///     Creates a code.
    /// </summary>
    /// <param name="tokenHash">Hash of the token in the cookie.</param>
    /// <param name="codeHash">Hash of the token and the code together.</param>
    /// <param name="user">The User the code is sent to, or null if none is sent.</param>
    /// <param name="isAfterPassword">Whether the User entered the correct password before.</param>
    /// <param name="isKnownBrowser">Whether the User signed in before in this browser.</param>
    /// <param name="now">The current time in UTC.</param>
    /// <param name="lifetime">How long the code works.</param>
    /// <returns>The code.</returns>
    public static EmailSignInCode Create(
        SecretHash tokenHash,
        SecretHash codeHash,
        User? user,
        bool isAfterPassword,
        bool isKnownBrowser,
        DateTime now,
        TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);
        ArgumentNullException.ThrowIfNull(codeHash);
        UtcGuard.EnsureUtc(now);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(lifetime, MaxLifetime);

        return new EmailSignInCode
        {
            TokenHash = tokenHash,
            CodeHash = codeHash,
            UserId = user?.Id,
            SecurityStamp = user?.SecurityStamp,
            NormalizedEmail = user?.NormalizedEmail,
            IsAfterPassword = isAfterPassword,
            IsKnownBrowser = isKnownBrowser,
            CreatedAt = now,
            ExpiresAt = now + lifetime
        };
    }

    /// <summary>
    ///     Checks whether the code can still be tried.
    /// </summary>
    /// <param name="now">The current time in UTC.</param>
    /// <returns><see langword="true"/> if it is unused, not expired and has attempts left.</returns>
    public bool IsOpen(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        return ConsumedAt is null && ExpiresAt > now && Attempts < MaxAttempts;
    }

    /// <summary>
    ///     Checks whether the code was sent to the User as they are now.
    /// </summary>
    /// <param name="user">The User.</param>
    /// <returns><see langword="true"/> if neither the Email nor the Security Stamp changed.</returns>
    public bool IsFor(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return UserId == user.Id
            && SecurityStamp == user.SecurityStamp
            && string.Equals(NormalizedEmail, user.NormalizedEmail, StringComparison.Ordinal);
    }
}
