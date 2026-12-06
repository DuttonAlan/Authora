// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Abstractions;

/// <summary>
///     Defines a contract for the browsers in which Users signed in before. Every change is a single atomic statement
///     that joins a running transaction and needs no separate save.
/// </summary>
public interface IKnownDeviceRepository
{
    /// <summary>
    ///     Get the browser with a token, if the User signed in there and it is not forgotten yet. Not tracked.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="tokenHash">The hash of the token in the cookie.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The browser, or null if it is unknown for the User.</returns>
    public Task<KnownDevice?> Find(Guid userId, SecretHash tokenHash, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Whether a browser with the token is known for any User.
    /// </summary>
    /// <param name="tokenHash">The hash of the token in the cookie.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the token is known.</returns>
    public Task<bool> TokenExists(SecretHash tokenHash, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Remembers a browser for a User, or resets its failed attempts and extends it if it is already known.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="tokenHash">The hash of the token in the cookie.</param>
    /// <param name="expiresAt">When the browser is forgotten (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the browser is saved.</returns>
    public Task Remember(Guid userId, SecretHash tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Counts a failed attempt in a browser and locks the User out there once there are too many.
    /// </summary>
    /// <param name="id">Id of the browser.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="maxFailedAttempts">The number of failures that lock the User out.</param>
    /// <param name="lockoutDuration">How long the lockout lasts.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>When the lockout in this browser ends, or null if there is none.</returns>
    public Task<DateTime?> RecordFailure(
        Guid id,
        DateTime now,
        int maxFailedAttempts,
        TimeSpan lockoutDuration,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///     Get when the last lockout of a User in one of their browsers ends.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The end of the latest lockout, which may have passed, or null if there was none.</returns>
    public Task<DateTime?> GetLockoutEnd(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Ends the lockouts and resets the failed attempts in all browsers of a User.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The number of browsers that had failed attempts or a lockout.</returns>
    public Task<int> Unlock(Guid userId, CancellationToken cancellationToken = default);
}
