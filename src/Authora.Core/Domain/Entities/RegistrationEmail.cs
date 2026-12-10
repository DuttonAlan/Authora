// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Records that a registration email was sent to an address, a link or the notice that an account exists, so the
///     number per address and hour can be limited. Kept for an hour.
/// </summary>
public sealed class RegistrationEmail
{
    private RegistrationEmail()
    {
    }

    /// <summary>
    ///     Id of the record.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     The normalized address the email went to.
    /// </summary>
    public string NormalizedEmail { get; private set; } = null!;

    /// <summary>
    ///     When the email was sent, in UTC.
    /// </summary>
    public DateTime SentAt { get; private set; }

    /// <summary>
    ///     Creates a record.
    /// </summary>
    /// <param name="normalizedEmail">The normalized address, see <see cref="User.Normalize(string)"/>.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns>The record.</returns>
    public static RegistrationEmail Create(string normalizedEmail, DateTime now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedEmail);
        UtcGuard.EnsureUtc(now);

        return new RegistrationEmail { NormalizedEmail = normalizedEmail, SentAt = now };
    }
}
