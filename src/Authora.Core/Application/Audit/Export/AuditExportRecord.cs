// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Audit.Export;

/// <summary>
///     An audit event as stored, with its link of the hash chain if it is sealed. The fields are the ones the hash
///     covers (see <see cref="Chain.AuditChainHash"/>); the Email and Name of the actor are not included, as they are
///     looked up when reading and may change.
/// </summary>
/// <param name="Id">Id of the event.</param>
/// <param name="OccurredAt">When the event occurred (UTC).</param>
/// <param name="Type">What happened.</param>
/// <param name="Outcome">Whether the action succeeded.</param>
/// <param name="ActorUserId">The User who acted, or null.</param>
/// <param name="ActorClientId">The Client that acted, or null.</param>
/// <param name="IpAddress">The IP address of the request, or null.</param>
/// <param name="TargetType">The kind of object the event is about, or null.</param>
/// <param name="TargetId">The Id of the object, or null.</param>
/// <param name="Details">A short description, or null.</param>
/// <param name="Sequence">The Sequence of the link, or null if the event is not sealed yet.</param>
/// <param name="PreviousHash">The hash of the previous link, or null if the event is not sealed yet.</param>
/// <param name="Hash">The hash of the link, or null if the event is not sealed yet.</param>
public sealed record AuditExportRecord(
    Guid Id,
    DateTime OccurredAt,
    string Type,
    AuditOutcome Outcome,
    Guid? ActorUserId,
    Guid? ActorClientId,
    string? IpAddress,
    string? TargetType,
    string? TargetId,
    string? Details,
    long? Sequence,
    string? PreviousHash,
    string? Hash);
