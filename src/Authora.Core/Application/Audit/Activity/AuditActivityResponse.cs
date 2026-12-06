// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Audit.Activity;

/// <summary>
///     How many events of each Type and outcome occurred in each hour of a period.
/// </summary>
/// <param name="From" example="2026-11-21T00:00:00Z">The start of the period (UTC), inclusive.</param>
/// <param name="To" example="2026-12-05T00:00:00Z">The end of the period (UTC), exclusive.</param>
/// <param name="Buckets">The hours with at least one event, oldest first. Hours without events are left out.</param>
public sealed record AuditActivityResponse(DateTime From, DateTime To, IReadOnlyList<AuditActivityBucket> Buckets);

/// <summary>
///     The number of events of one Type and outcome in one hour.
/// </summary>
/// <param name="Hour" example="2026-12-04T09:00:00Z">The start of the hour (UTC).</param>
/// <param name="Type" example="account.sign-in">The Type of the events.</param>
/// <param name="Outcome" example="Succeeded">The outcome of the events.</param>
/// <param name="Count" example="42">The number of events.</param>
public sealed record AuditActivityBucket(DateTime Hour, string Type, AuditOutcome Outcome, int Count);
