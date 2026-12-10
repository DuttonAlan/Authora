// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to access the templates.</param>
public sealed class EmailTemplateRepository(AuthoraContext context) : IEmailTemplateRepository
{
    /// <inheritdoc/>
    public async Task<EmailTemplate?> GetAsNoTracking(EmailType type, string language, CancellationToken cancellationToken = default)
    {
        return await context.EmailTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(template => template.Type == type && template.Language == language, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<EmailTemplate>> GetAsNoTracking(EmailType type, IReadOnlyCollection<string> languages, CancellationToken cancellationToken = default)
    {
        return await context.EmailTemplates
            .AsNoTracking()
            .Where(template => template.Type == type && languages.Contains(template.Language))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<EmailTemplate>> GetAllAsNoTracking(CancellationToken cancellationToken = default)
    {
        return await context.EmailTemplates
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<EmailTemplate?> GetForUpdate(EmailType type, string language, CancellationToken cancellationToken = default)
    {
        return await context.EmailTemplates
            .FirstOrDefaultAsync(template => template.Type == type && template.Language == language, cancellationToken);
    }

    /// <inheritdoc/>
    public void Add(EmailTemplate template)
    {
        context.EmailTemplates.Add(template);
    }

    /// <inheritdoc/>
    public void Remove(EmailTemplate template)
    {
        context.EmailTemplates.Remove(template);
    }

    /// <inheritdoc/>
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }
}
