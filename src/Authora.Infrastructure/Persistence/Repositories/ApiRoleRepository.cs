// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the API Roles.</param>
public sealed class ApiRoleRepository(AuthoraContext context) : IApiRoleRepository
{
    /// <inheritdoc/>
    public async Task CreateApiRole(ApiRole apiRole, CancellationToken cancellationToken = default)
    {
        context.ApiRoles.Add(apiRole);

        await SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<ApiRole?> GetApiRoleById(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.ApiRoles
            .Include(apiRole => apiRole.Client)
            .FirstOrDefaultAsync(apiRole => apiRole.Id == id, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ApiRole>> GetApiRolesOfClient(Guid clientId, CancellationToken cancellationToken = default)
    {
        return await context.ApiRoles
            .AsNoTracking()
            .Where(apiRole => apiRole.ClientId == clientId)
            .OrderBy(apiRole => apiRole.Name)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<bool> NameExists(Guid clientId, string name, CancellationToken cancellationToken = default)
    {
        return await context.ApiRoles
            .AnyAsync(apiRole => apiRole.ClientId == clientId && apiRole.Name == name, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetApiRoleNamesOfUser(Guid userId, Guid clientId, CancellationToken cancellationToken = default)
    {
        var users = context.Users
            .Where(user => user.Id == userId)
            .Where(user => user.State == UserState.Active || user.State == UserState.Inactive);

        var direct = users
            .SelectMany(user => user.ApiRoles)
            .Where(apiRole => apiRole.ClientId == clientId)
            .Select(apiRole => apiRole.Name);

        var throughGroups = users
            .SelectMany(user => user.Groups)
            .SelectMany(group => group.ApiRoles)
            .Where(apiRole => apiRole.ClientId == clientId)
            .Select(apiRole => apiRole.Name);

        var names = await direct
            .Union(throughGroups)
            .ToListAsync(cancellationToken);

        // Ordered here: the database may sort by its collation, the claim by ordinal comparison.
        return names.Order(StringComparer.Ordinal).ToList();
    }

    /// <inheritdoc/>
    public async Task DeleteApiRole(ApiRole apiRole, CancellationToken cancellationToken = default)
    {
        // user_api_roles and group_api_roles are removed by the database (cascade delete).
        context.ApiRoles.Remove(apiRole);

        await SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            throw new ConflictException("The Name is already used by another API Role of the API.", exception);
        }
    }
}
