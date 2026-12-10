// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the policy.</param>
public sealed class RegistrationPolicyRepository(AuthoraContext context) : IRegistrationPolicyRepository
{
    /// <inheritdoc/>
    public async Task<RegistrationPolicy> GetCurrent(CancellationToken cancellationToken = default)
    {
        return await context.RegistrationPolicies
            .AsNoTracking()
            .FirstOrDefaultAsync(policy => policy.Id == RegistrationPolicy.SingletonId, cancellationToken)
            ?? RegistrationPolicy.CreateDefault();
    }

    /// <inheritdoc/>
    public async Task<RegistrationPolicy> GetForUpdate(CancellationToken cancellationToken = default)
    {
        var policy = await context.RegistrationPolicies
            .FirstOrDefaultAsync(policy => policy.Id == RegistrationPolicy.SingletonId, cancellationToken);

        return policy ?? context.RegistrationPolicies.Add(RegistrationPolicy.CreateDefault()).Entity;
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }
}
