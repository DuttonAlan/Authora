// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.Audit.Activity;

/// <summary>
///     The Service to count the events of the audit log per hour, for the charts of the admin interface.
/// </summary>
/// <param name="auditEventRepository">An Instance of a IAuditEventRepository to count the events.</param>
public sealed class GetAuditActivityService(IAuditEventRepository auditEventRepository)
{
    /// <summary>
    ///     The longest period that can be counted at once.
    /// </summary>
    public static readonly TimeSpan MaxPeriod = TimeSpan.FromDays(92);

    /// <summary>
    ///     Counts the events per hour, Type and outcome.
    /// </summary>
    /// <param name="from">The start of the period, inclusive. Rounded down to the full hour.</param>
    /// <param name="to">The end of the period, exclusive.</param>
    /// <param name="type">A Type (e.g. <c>account.sign-in</c>) or an area (e.g. <c>account</c>), or null for all events.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The counts of the hours with events.</returns>
    /// <exception cref="DomainValidationException">Thrown when <paramref name="from"/> is not before <paramref name="to"/> or the period is longer than <see cref="MaxPeriod"/>.</exception>
    public async Task<AuditActivityResponse> ExecuteAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? type = null,
        CancellationToken cancellationToken = default)
    {
        var start = from.UtcDateTime;
        start = new DateTime(start.Year, start.Month, start.Day, start.Hour, 0, 0, DateTimeKind.Utc);
        var end = to.UtcDateTime;

        if (start >= end)
        {
            throw new DomainValidationException("'from' must be before 'to'.", nameof(from));
        }

        if (end - start > MaxPeriod)
        {
            throw new DomainValidationException($"The period must not be longer than {MaxPeriod.TotalDays} days.", nameof(to));
        }

        var buckets = await auditEventRepository.CountPerHour(start, end, type, cancellationToken);

        return new AuditActivityResponse(start, end, buckets);
    }
}
