// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Audit.Chain;

/// <summary>
///     Computes the hashes of the audit chain.
/// </summary>
/// <remarks>
///     The hash is SHA-256 over a JSON array of the Sequence, the previous hash and every field of the event, so field
///     boundaries are unambiguous. <see cref="AuditEvent.OccurredAt"/> is written with microseconds, the precision
///     PostgreSQL stores, so an event hashes the same before and after it was saved. Changing the format breaks every
///     existing chain.
/// </remarks>
public static class AuditChainHash
{
    /// <summary>
    ///     The previous hash of the first link.
    /// </summary>
    public static readonly string Genesis = new('0', AuditChainLink.HashLength);

    /// <summary>
    ///     Computes the hash of a link.
    /// </summary>
    /// <param name="sequence">The Sequence of the link.</param>
    /// <param name="previousHash">The hash of the previous link, or <see cref="Genesis"/>.</param>
    /// <param name="auditEvent">The sealed event, as stored in the database.</param>
    /// <returns>The hash as lowercase hex.</returns>
    public static string Compute(long sequence, string previousHash, AuditEvent auditEvent)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);

        return Compute(
            sequence,
            previousHash,
            auditEvent.Id,
            auditEvent.OccurredAt,
            auditEvent.Type,
            auditEvent.Outcome,
            auditEvent.ActorUserId,
            auditEvent.ActorClientId,
            auditEvent.IpAddress,
            auditEvent.TargetType,
            auditEvent.TargetId,
            auditEvent.Details);
    }

    /// <summary>
    ///     Computes the hash of a link from the stored fields of its event. Used by <see cref="Compute(long, string, AuditEvent)"/>
    ///     and by the offline verification of an export (<c>tools/audit-export-verify</c>), so both compute the same hash.
    /// </summary>
    /// <param name="sequence">The Sequence of the link.</param>
    /// <param name="previousHash">The hash of the previous link, or <see cref="Genesis"/>.</param>
    /// <param name="id">The Id of the event.</param>
    /// <param name="occurredAt">When the event occurred (UTC), as stored.</param>
    /// <param name="type">The Type of the event.</param>
    /// <param name="outcome">The outcome of the event.</param>
    /// <param name="actorUserId">The User who acted, or null.</param>
    /// <param name="actorClientId">The Client that acted, or null.</param>
    /// <param name="ipAddress">The IP address, or null.</param>
    /// <param name="targetType">The kind of object, or null.</param>
    /// <param name="targetId">The Id of the object, or null.</param>
    /// <param name="details">The details, or null.</param>
    /// <returns>The hash as lowercase hex.</returns>
    public static string Compute(
        long sequence,
        string previousHash,
        Guid id,
        DateTime occurredAt,
        string type,
        AuditOutcome outcome,
        Guid? actorUserId,
        Guid? actorClientId,
        string? ipAddress,
        string? targetType,
        string? targetId,
        string? details)
    {
        ArgumentNullException.ThrowIfNull(previousHash);

        using var buffer = new MemoryStream();

        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(sequence);
            writer.WriteStringValue(previousHash);
            writer.WriteStringValue(id.ToString("D"));
            writer.WriteStringValue(occurredAt.ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ", CultureInfo.InvariantCulture));
            writer.WriteStringValue(type);
            writer.WriteStringValue(outcome.ToString());
            WriteNullable(writer, actorUserId?.ToString("D"));
            WriteNullable(writer, actorClientId?.ToString("D"));
            WriteNullable(writer, ipAddress);
            WriteNullable(writer, targetType);
            WriteNullable(writer, targetId);
            WriteNullable(writer, details);
            writer.WriteEndArray();
        }

        return Convert.ToHexStringLower(SHA256.HashData(buffer.ToArray()));
    }

    private static void WriteNullable(Utf8JsonWriter writer, string? value)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }
    }
}
