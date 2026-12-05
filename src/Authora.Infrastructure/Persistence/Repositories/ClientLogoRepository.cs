// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the logos.</param>
public sealed class ClientLogoRepository(AuthoraContext context) : IClientLogoRepository
{
    /// <inheritdoc/>
    public async Task<ClientLogo?> GetLogo(Guid clientId, CancellationToken cancellationToken = default)
    {
        return await context.ClientLogos
            .FirstOrDefaultAsync(logo => logo.ClientId == clientId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ClientLogo?> GetLogoAsNoTracking(Guid clientId, CancellationToken cancellationToken = default)
    {
        return await context.ClientLogos
            .AsNoTracking()
            .FirstOrDefaultAsync(logo => logo.ClientId == clientId, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<string?> GetLogoVersion(Guid clientId, CancellationToken cancellationToken = default)
    {
        return await context.ClientLogos
            .Where(logo => logo.ClientId == clientId)
            .Select(logo => logo.Version)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public void AddLogo(ClientLogo logo)
    {
        context.ClientLogos.Add(logo);
    }

    /// <inheritdoc/>
    public void RemoveLogo(ClientLogo logo)
    {
        context.ClientLogos.Remove(logo);
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }
}
