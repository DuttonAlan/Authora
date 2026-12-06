// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Oidc;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.SigningKeys;

/// <summary>
///     Derives the states of the signing keys Authora manages from their timestamps. Shared by the maintenance, the
///     admin API, the provider of the keys and the health check, so they all agree on which key signs.
/// </summary>
public static class SigningKeySchedule
{
    /// <summary>
    ///     The key that signs at a point in time: of the published keys whose activation has passed, the one that
    ///     activated last.
    /// </summary>
    /// <param name="keys">The keys.</param>
    /// <param name="now">The point in time (UTC).</param>
    /// <returns>The active key, or <see langword="null"/> if there is none.</returns>
    public static ManagedSigningKey? GetActive(IEnumerable<ManagedSigningKey> keys, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(keys);

        return keys
            .Where(key => key.HasActivated(now))
            .OrderByDescending(key => key.ActivatesAt)
            .ThenByDescending(key => key.CreatedAt)
            .FirstOrDefault();
    }

    /// <summary>
    ///     The published key that activates next.
    /// </summary>
    /// <param name="keys">The keys.</param>
    /// <param name="now">The point in time (UTC).</param>
    /// <returns>The next key, or <see langword="null"/> if there is none.</returns>
    public static ManagedSigningKey? GetNext(IEnumerable<ManagedSigningKey> keys, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(keys);

        return keys
            .Where(key => key.IsPublished && key.ActivatesAt > now)
            .OrderBy(key => key.ActivatesAt)
            .FirstOrDefault();
    }

    /// <summary>
    ///     When the active key is due to be replaced.
    /// </summary>
    /// <param name="active">The active key.</param>
    /// <param name="options">The settings with the rotation interval.</param>
    /// <returns>The point in time (UTC).</returns>
    public static DateTime GetRotationDue(ManagedSigningKey active, AutomaticKeysOptions options)
    {
        ArgumentNullException.ThrowIfNull(active);
        ArgumentNullException.ThrowIfNull(options);

        return active.ActivatesAt + options.RotationInterval;
    }

    /// <summary>
    ///     The state of a key at a point in time.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="active">The active key, see <see cref="GetActive"/>.</param>
    /// <param name="now">The point in time (UTC).</param>
    /// <returns>The state.</returns>
    public static SigningKeyState GetState(ManagedSigningKey key, ManagedSigningKey? active, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (key.RevokedAt is not null)
        {
            return SigningKeyState.Revoked;
        }

        if (!key.IsPublished)
        {
            return SigningKeyState.Removed;
        }

        if (key.ActivatesAt > now)
        {
            return SigningKeyState.Next;
        }

        return key == active ? SigningKeyState.Active : SigningKeyState.Retired;
    }
}
