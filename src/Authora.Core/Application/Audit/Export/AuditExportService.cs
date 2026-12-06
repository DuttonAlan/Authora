// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers;
using System.Globalization;
using System.Text.Json;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit.Search;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.Audit.Export;

/// <summary>
///     Writes the audit events of a range as NDJSON (one JSON object per line), with their links of the hash chain, for
///     archiving and offline verification (<c>tools/audit-export-verify</c>).
/// </summary>
/// <remarks>
///     <para>
///         The lines are written as they are read, in the order of the chain. Events that are not sealed yet are left
///         out and counted in the trailer. The last line is the trailer, <c>{"export": {...}}</c>, with the range, the
///         counts, the first and last Sequence and the chain head at the end of the export. An export without its
///         trailer was cut off.
///     </para>
///     <para>
///         The export is recorded as <c>audit.exported</c>, also when it was cut off, with the number of events written.
///     </para>
/// </remarks>
/// <param name="auditEventRepository">Reads the events with their links.</param>
/// <param name="auditChainRepository">Reads the chain head for the trailer.</param>
/// <param name="auditLog">Records the export.</param>
public sealed class AuditExportService(
    IAuditEventRepository auditEventRepository,
    IAuditChainRepository auditChainRepository,
    IAuditLog auditLog)
{
    /// <summary>
    ///     The longest range of one export.
    /// </summary>
    public static readonly TimeSpan MaxRange = TimeSpan.FromDays(31);

    /// <summary>
    ///     Exports the events of the range to the stream.
    /// </summary>
    /// <param name="request">The range and filter.</param>
    /// <param name="output">The stream to write the NDJSON to. Not closed.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the export.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="DomainValidationException">Thrown when <c>From</c> is not before <c>To</c>, or the range is longer than <see cref="MaxRange"/>.</exception>
    public async Task<AuditExportResponse> ExecuteAsync(AuditExportRequest request, Stream output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);

        Validate(request);

        var count = 0L;
        var unsealed = 0L;
        long? first = null;
        long? last = null;
        var completed = false;

        try
        {
            var filter = new AuditEventFilter(request.Type, From: request.From, To: request.To);

            await foreach (var record in auditEventRepository.Export(filter, cancellationToken))
            {
                if (record.Sequence is not { } sequence)
                {
                    unsealed++;
                    continue;
                }

                await WriteEventAsync(record, sequence, output, cancellationToken);

                count++;
                first ??= sequence;
                last = sequence;
            }

            var head = await auditChainRepository.GetLastLink(cancellationToken);

            await WriteTrailerAsync(request, count, unsealed, first, last, head, output, cancellationToken);

            completed = true;
        }
        finally
        {
            // Also when the client went away: what left the server is recorded. Not cancelled with the request.
            var type = string.IsNullOrWhiteSpace(request.Type) ? "all types" : $"type '{request.Type.Trim()}'";
            var details = $"{request.From:O} to {request.To:O}, {type}, {count} events {(completed ? "exported" : "exported before the export was cut off")}";

            await auditLog.RecordNowAsync(
                new AuditEntry(AuditEventTypes.Audit.Exported, Details: details) with
                {
                    Outcome = completed ? AuditOutcome.Succeeded : AuditOutcome.Failed
                },
                CancellationToken.None);
        }

        return new AuditExportResponse(count, unsealed, first, last);
    }

    /// <summary>
    ///     Checks the range of an export. Called before anything is written, so an invalid range is a validation error.
    /// </summary>
    /// <param name="request">The range and filter.</param>
    /// <exception cref="DomainValidationException">Thrown when <c>From</c> is not before <c>To</c>, or the range is longer than <see cref="MaxRange"/>.</exception>
    public static void Validate(AuditExportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.From >= request.To)
        {
            throw new DomainValidationException("'from' must be before 'to'.", nameof(request));
        }

        if (request.To - request.From > MaxRange)
        {
            throw new DomainValidationException($"An export covers at most {MaxRange.TotalDays} days; split the range.", nameof(request));
        }
    }

    private static async Task WriteEventAsync(AuditExportRecord record, long sequence, Stream output, CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("id", record.Id);
            json.WriteString("occurredAt", record.OccurredAt.ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ", CultureInfo.InvariantCulture));
            json.WriteString("type", record.Type);
            json.WriteString("outcome", record.Outcome.ToString());
            WriteNullable(json, "actorUserId", record.ActorUserId?.ToString("D"));
            WriteNullable(json, "actorClientId", record.ActorClientId?.ToString("D"));
            WriteNullable(json, "ipAddress", record.IpAddress);
            WriteNullable(json, "targetType", record.TargetType);
            WriteNullable(json, "targetId", record.TargetId);
            WriteNullable(json, "details", record.Details);
            json.WriteNumber("sequence", sequence);
            json.WriteString("previousHash", record.PreviousHash);
            json.WriteString("hash", record.Hash);
            json.WriteEndObject();
        }

        buffer.Write("\n"u8);

        await output.WriteAsync(buffer.WrittenMemory, cancellationToken);
    }

    private static async Task WriteTrailerAsync(
        AuditExportRequest request,
        long count,
        long unsealed,
        long? first,
        long? last,
        AuditChainLink? head,
        Stream output,
        CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartObject("export");
            json.WriteString("from", request.From.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture));
            json.WriteString("to", request.To.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture));
            WriteNullable(json, "type", string.IsNullOrWhiteSpace(request.Type) ? null : request.Type.Trim());
            json.WriteNumber("count", count);
            json.WriteNumber("unsealedEvents", unsealed);
            WriteNullableNumber(json, "firstSequence", first);
            WriteNullableNumber(json, "lastSequence", last);

            if (head is null)
            {
                json.WriteNull("chainHead");
            }
            else
            {
                json.WriteStartObject("chainHead");
                json.WriteNumber("sequence", head.Sequence);
                json.WriteString("hash", head.Hash);
                json.WriteEndObject();
            }

            json.WriteEndObject();
            json.WriteEndObject();
        }

        buffer.Write("\n"u8);

        await output.WriteAsync(buffer.WrittenMemory, cancellationToken);
    }

    private static void WriteNullable(Utf8JsonWriter json, string name, string? value)
    {
        if (value is null)
        {
            json.WriteNull(name);
        }
        else
        {
            json.WriteString(name, value);
        }
    }

    private static void WriteNullableNumber(Utf8JsonWriter json, string name, long? value)
    {
        if (value is null)
        {
            json.WriteNull(name);
        }
        else
        {
            json.WriteNumber(name, value.Value);
        }
    }
}
