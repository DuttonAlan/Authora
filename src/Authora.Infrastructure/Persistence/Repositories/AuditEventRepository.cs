// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Runtime.CompilerServices;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit.Activity;
using Authora.Core.Application.Audit.Export;
using Authora.Core.Application.Audit.Search;
using Authora.Core.Application.Paging;
using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence.Repositories;

/// <inheritdoc/>
/// <param name="context">The DbContext to read the events.</param>
public sealed class AuditEventRepository(AuthoraContext context) : IAuditEventRepository
{
    /// <inheritdoc/>
    public async Task<PagedResponse<AuditEventResponse>> Search(
        AuditEventFilter filter,
        PageRequest page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);

        var query = context.AuditEvents.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var type = filter.Type.Trim();
            var area = $"{type}.";

            // An area matches all of its Types, e.g. "user" matches "user.created".
            query = query.Where(auditEvent => auditEvent.Type == type || auditEvent.Type.StartsWith(area));
        }

        if (filter.ActorUserId is not null)
        {
            query = query.Where(auditEvent => auditEvent.ActorUserId == filter.ActorUserId);
        }

        if (!string.IsNullOrWhiteSpace(filter.TargetType))
        {
            query = query.Where(auditEvent => auditEvent.TargetType == filter.TargetType);
        }

        if (!string.IsNullOrWhiteSpace(filter.TargetId))
        {
            query = query.Where(auditEvent => auditEvent.TargetId == filter.TargetId);
        }

        if (filter.Outcome is not null)
        {
            query = query.Where(auditEvent => auditEvent.Outcome == filter.Outcome);
        }

        if (filter.From is not null)
        {
            var from = filter.From.Value.UtcDateTime;
            query = query.Where(auditEvent => auditEvent.OccurredAt >= from);
        }

        if (filter.To is not null)
        {
            var to = filter.To.Value.UtcDateTime;
            query = query.Where(auditEvent => auditEvent.OccurredAt < to);
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await Project(query
                .OrderByDescending(auditEvent => auditEvent.OccurredAt)
                .ThenByDescending(auditEvent => auditEvent.Id)
                .Skip(page.Skip)
                .Take(page.Size))
            .ToListAsync(cancellationToken);

        return new PagedResponse<AuditEventResponse>(items, total);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<AuditEventResponse>> GetByIds(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var idList = ids.ToArray();

        return await Project(context.AuditEvents
                .AsNoTracking()
                .Where(auditEvent => idList.Contains(auditEvent.Id)))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<AuditExportRecord> Export(
        AuditEventFilter filter,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        if (filter.From is null || filter.To is null)
        {
            throw new ArgumentException("An export needs a range.", nameof(filter));
        }

        var from = filter.From.Value.UtcDateTime;
        var to = filter.To.Value.UtcDateTime;

        var events = context.AuditEvents
            .AsNoTracking()
            .Where(auditEvent => auditEvent.OccurredAt >= from && auditEvent.OccurredAt < to);

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var type = filter.Type.Trim();
            var area = $"{type}.";

            events = events.Where(auditEvent => auditEvent.Type == type || auditEvent.Type.StartsWith(area));
        }

        // A left join: an event that is not sealed yet has no link, and comes last, with no Sequence.
        var rows = events
            .GroupJoin(context.AuditChainLinks, auditEvent => auditEvent.Id, link => link.EventId, (auditEvent, links) => new { auditEvent, links })
            .SelectMany(row => row.links.DefaultIfEmpty(), (row, link) => new { row.auditEvent, link })
            .OrderBy(row => row.link!.Sequence)
            .ThenBy(row => row.auditEvent.OccurredAt)
            .ThenBy(row => row.auditEvent.Id)
            .Select(row => new AuditExportRecord(
                row.auditEvent.Id,
                row.auditEvent.OccurredAt,
                row.auditEvent.Type,
                row.auditEvent.Outcome,
                row.auditEvent.ActorUserId,
                row.auditEvent.ActorClientId,
                row.auditEvent.IpAddress,
                row.auditEvent.TargetType,
                row.auditEvent.TargetId,
                row.auditEvent.Details,
                row.link!.Sequence,
                row.link!.PreviousHash,
                row.link!.Hash));

        await foreach (var record in rows.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            yield return record;
        }
    }

    /// <inheritdoc/>
    public async Task<AuditEventResponse?> GetLatest(string type, CancellationToken cancellationToken = default)
    {
        return await Project(context.AuditEvents
                .AsNoTracking()
                .Where(auditEvent => auditEvent.Type == type)
                .OrderByDescending(auditEvent => auditEvent.OccurredAt)
                .ThenByDescending(auditEvent => auditEvent.Id)
                .Take(1))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<AuditActivityBucket>> CountPerHour(
        DateTime from,
        DateTime to,
        string? type,
        CancellationToken cancellationToken = default)
    {
        var query = context.AuditEvents
            .AsNoTracking()
            .Where(auditEvent => auditEvent.OccurredAt >= from && auditEvent.OccurredAt < to);

        if (!string.IsNullOrWhiteSpace(type))
        {
            var exact = type.Trim();
            var area = $"{exact}.";
            query = query.Where(auditEvent => auditEvent.Type == exact || auditEvent.Type.StartsWith(area));
        }

        // The hours start at the minute of 'from' (e.g. :30 for a client at +05:30): the times are shifted back by it,
        // grouped by their UTC hour, and the hours shifted forward again.
        var shift = from.Minute;

        // Grouped in the database, so only the counts are read, not the events.
        var rows = await query
            .Select(auditEvent => new
            {
                Shifted = auditEvent.OccurredAt.AddMinutes(-shift),
                auditEvent.Type,
                auditEvent.Outcome
            })
            .GroupBy(auditEvent => new
            {
                auditEvent.Shifted.Date,
                auditEvent.Shifted.Hour,
                auditEvent.Type,
                auditEvent.Outcome
            })
            .Select(group => new { group.Key.Date, group.Key.Hour, group.Key.Type, group.Key.Outcome, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new AuditActivityBucket(
                DateTime.SpecifyKind(row.Date, DateTimeKind.Utc).AddHours(row.Hour).AddMinutes(shift),
                row.Type,
                row.Outcome,
                row.Count))
            .OrderBy(bucket => bucket.Hour)
            .ThenBy(bucket => bucket.Type, StringComparer.Ordinal)
            .ThenBy(bucket => bucket.Outcome)
            .ToList();
    }

    // The Email and Client Name are looked up when reading, so they are current and are not copied into the log.
    private IQueryable<AuditEventResponse> Project(IQueryable<AuditEvent> events)
    {
        return events.Select(auditEvent => new AuditEventResponse(
            auditEvent.Id,
            auditEvent.OccurredAt,
            auditEvent.Type,
            auditEvent.Outcome,
            auditEvent.ActorUserId,
            context.Users.Where(user => user.Id == auditEvent.ActorUserId).Select(user => user.Email).FirstOrDefault(),
            auditEvent.ActorClientId,
            context.Clients.Where(client => client.Id == auditEvent.ActorClientId).Select(client => client.Name).FirstOrDefault(),
            auditEvent.IpAddress,
            auditEvent.TargetType,
            auditEvent.TargetId,
            auditEvent.Details));
    }
}
