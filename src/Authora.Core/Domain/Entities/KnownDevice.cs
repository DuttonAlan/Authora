// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     A browser in which a User completed a sign-in. Its failed attempts are counted here instead of on the User, so
///     someone who guesses passwords elsewhere cannot lock the User out of it.
/// </summary>
/// <remarks>
///     The browser keeps a random token in a cookie. Several Users of one browser share the token, with a row each. It
///     proves nothing but an earlier sign-in, and never replaces the password or a second factor. Rows are written by
///     <see cref="Abstractions.IKnownDeviceRepository"/> only.
/// </remarks>
public sealed class KnownDevice
{
    /// <summary>
    ///     How long a browser is remembered after the last sign-in.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(180);

    private KnownDevice()
    {
        TokenHash = null!;
    }

    /// <summary>
    ///     The unique identifier.
    /// </summary>
    public Guid Id { get; private set; }

    /// <summary>
    ///     Id of the User who signed in.
    /// </summary>
    public Guid UserId { get; private set; }

    /// <summary>
    ///     Hash of the token in the cookie of the browser.
    /// </summary>
    public SecretHash TokenHash { get; private set; }

    /// <summary>
    ///     Failed attempts of the User in this browser since the last success or lockout.
    /// </summary>
    public int FailedCount { get; private set; }

    /// <summary>
    ///     Until when the User is locked out in this browser (UTC), or null.
    /// </summary>
    public DateTime? LockoutEndAt { get; private set; }

    /// <summary>
    ///     When the browser is forgotten (UTC).
    /// </summary>
    public DateTime ExpiresAt { get; private set; }

    /// <summary>
    ///     Whether the User is locked out in this browser.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns><see langword="true"/> if the lockout has not ended yet.</returns>
    public bool IsLockedOut(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        return LockoutEndAt > now;
    }
}
