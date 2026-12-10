// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;
using System.Text;

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the registrations.</param>
public sealed class PendingRegistrationRepository(AuthoraContext context) : IPendingRegistrationRepository
{
    /// <inheritdoc/>
    public async Task<ITransaction> BeginForEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedEmail);

        return await context.BeginLockedTransactionAsync(
            AdvisoryLockKeys.Registrations,
            TransactionExtensions.LockKey([EmailLockId(normalizedEmail)]),
            cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<int> CountEmailsSentSince(string normalizedEmail, DateTime since, CancellationToken cancellationToken = default)
    {
        return await context.RegistrationEmails
            .CountAsync(email => email.NormalizedEmail == normalizedEmail && email.SentAt > since, cancellationToken);
    }

    /// <inheritdoc/>
    public void AddEmail(RegistrationEmail email)
    {
        context.RegistrationEmails.Add(email);
    }

    /// <inheritdoc/>
    public void AddRequest(PendingRegistration request)
    {
        context.PendingRegistrations.Add(request);
    }

    /// <inheritdoc/>
    public async Task<PendingRegistration?> FindByTokenHash(SecretHash tokenHash, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        return await context.PendingRegistrations
            .AsNoTracking()
            .FirstOrDefaultAsync(request => request.TokenHash == tokenHash, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<int> DeleteRequestsForEmail(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        return await context.PendingRegistrations
            .Where(request => request.NormalizedEmail == normalizedEmail)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }

    // The lock keys are derived from Ids, so the address is turned into one, the same in every instance.
    private static Guid EmailLockId(string normalizedEmail)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(Encoding.UTF8.GetBytes(normalizedEmail), hash);

        return new Guid(hash[..16]);
    }
}
