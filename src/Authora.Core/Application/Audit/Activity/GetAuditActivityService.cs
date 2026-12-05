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
    ///     Counts the events per hour, Type and outcome. The hours are counted from <paramref name="from"/>.
    /// </summary>
    /// <param name="from">The start of the period, inclusive, and of the first hour. Rounded down to the full minute.</param>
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
        // Checked before rounding, so a 'from' after 'to' within the same minute is rejected too.
        if (from >= to)
        {
            throw new DomainValidationException("'from' must be before 'to'.", nameof(from));
        }

        // Rounded down to the full minute, not the hour: the hours are counted from 'from', so a client in a time zone
        // with an offset of e.g. +05:30 gets hours that start at its own full hours, and adds them up into its days.
        var start = from.UtcDateTime;
        start = new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute, 0, DateTimeKind.Utc);
        var end = to.UtcDateTime;

        if (end - start > MaxPeriod)
        {
            throw new DomainValidationException($"The period must not be longer than {MaxPeriod.TotalDays} days.", nameof(to));
        }

        var buckets = await auditEventRepository.CountPerHour(start, end, type, cancellationToken);

        return new AuditActivityResponse(start, end, buckets);
    }
}
