// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the Branding.</param>
public sealed class BrandingRepository(AuthoraContext context) : IBrandingRepository
{
    /// <inheritdoc/>
    public async Task<Branding?> GetBranding(CancellationToken cancellationToken = default)
    {
        return await context.Branding
            .FirstOrDefaultAsync(branding => branding.Id == Branding.SingletonId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<Branding?> GetBrandingAsNoTracking(CancellationToken cancellationToken = default)
    {
        return await context.Branding
            .AsNoTracking()
            .FirstOrDefaultAsync(branding => branding.Id == Branding.SingletonId, cancellationToken);
    }

    /// <inheritdoc/>
    public void AddBranding(Branding branding)
    {
        context.Branding.Add(branding);
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }
}
