// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Audit.Export;

/// <summary>
///     The range and filter of an export of the audit log.
/// </summary>
/// <param name="From">The start of the range, inclusive.</param>
/// <param name="To">The end of the range, exclusive. At most <see cref="AuditExportService.MaxRange"/> after <paramref name="From"/>.</param>
/// <param name="Type">A Type or an area, as in the search, or null for all events.</param>
public sealed record AuditExportRequest(DateTimeOffset From, DateTimeOffset To, string? Type = null);
