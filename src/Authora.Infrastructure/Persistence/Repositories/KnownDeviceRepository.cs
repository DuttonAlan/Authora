// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;
using Authora.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the browsers.</param>
public sealed class KnownDeviceRepository(AuthoraContext context) : IKnownDeviceRepository
{
    /// <inheritdoc/>
    public async Task<KnownDevice?> Find(Guid userId, SecretHash tokenHash, DateTime now, CancellationToken cancellationToken = default)
    {
        return await context.KnownDevices
            .AsNoTracking()
            .FirstOrDefaultAsync(
                device => device.UserId == userId && device.TokenHash == tokenHash && device.ExpiresAt > now,
                cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> TokenExists(SecretHash tokenHash, DateTime now, CancellationToken cancellationToken = default)
    {
        return await context.KnownDevices
            .AnyAsync(device => device.TokenHash == tokenHash && device.ExpiresAt > now, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task Remember(Guid userId, SecretHash tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        await context.Database.ExecuteSqlRawAsync(
            KnownDeviceConfiguration.RememberSql,
            [Guid.NewGuid(), userId, tokenHash.Value, expiresAt],
            cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<DateTime?> RecordFailure(
        Guid id,
        DateTime now,
        int maxFailedAttempts,
        TimeSpan lockoutDuration,
        CancellationToken cancellationToken = default)
    {
        DateTime? lockoutEndAt = now + lockoutDuration;

        // A single UPDATE, like IUserRepository.RecordFailedSignIn, so concurrent failed attempts are all counted.
        await context.KnownDevices
            .Where(device => device.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        device => device.LockoutEndAt,
                        device => device.FailedCount + 1 >= maxFailedAttempts ? lockoutEndAt : device.LockoutEndAt)
                    .SetProperty(
                        device => device.FailedCount,
                        device => device.FailedCount + 1 >= maxFailedAttempts ? 0 : device.FailedCount + 1),
                cancellationToken);

        return await context.KnownDevices
            .Where(device => device.Id == id)
            .Select(device => device.LockoutEndAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<DateTime?> GetLockoutEnd(Guid userId, CancellationToken cancellationToken = default)
    {
        return await context.KnownDevices
            .Where(device => device.UserId == userId)
            .MaxAsync(device => device.LockoutEndAt, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<int> Unlock(Guid userId, CancellationToken cancellationToken = default)
    {
        return await context.KnownDevices
            .Where(device => device.UserId == userId && (device.FailedCount > 0 || device.LockoutEndAt != null))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(device => device.FailedCount, 0)
                    .SetProperty(device => device.LockoutEndAt, (DateTime?)null),
                cancellationToken);
    }
}
