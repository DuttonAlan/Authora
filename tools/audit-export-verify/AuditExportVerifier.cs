// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;
using System.Text.Json;

using Authora.Core.Application.Audit.Chain;
using Authora.Core.Domain.Enums;

namespace Authora.Tools.AuditExportVerify;

/// <summary>
///     Verifies an NDJSON audit export as written by <c>GET /api/audit-events/export</c>, without the server or its database.
/// </summary>
/// <remarks>
///     The hash of every line is recomputed with <see cref="AuditChainHash.Compute(long, string, Guid, DateTime, string, AuditOutcome, Guid?, Guid?, string?, string?, string?, string?)"/>,
///     the function the server seals with. Consecutive sequences must link by hash. Gaps are reported as notes: a filtered
///     export or an export that starts or ends in the middle of the chain has them by design.
/// </remarks>
internal static class AuditExportVerifier
{
    private const string TimeFormat = "yyyy-MM-ddTHH:mm:ss.ffffffZ";

    /// <summary>
    ///     Verifies the export read from the reader.
    /// </summary>
    /// <param name="reader">The NDJSON export.</param>
    /// <param name="expectedPreviousHash">The chain hash the export must continue from, or null to skip that check.</param>
    /// <returns>The problems found, and a summary when there are none.</returns>
    internal static VerificationResult Verify(TextReader reader, string? expectedPreviousHash)
    {
        var errors = new List<string>();
        var events = new List<ExportedEvent>();
        var notes = new List<string>();
        Trailer? trailer = null;
        var sawTrailer = false;
        var lineNumber = 0;

        string? line;

        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;

            if (line.Length == 0)
            {
                continue;
            }

            if (sawTrailer)
            {
                errors.Add($"line {lineNumber}: data after the trailer");
                continue;
            }

            JsonDocument document;

            try
            {
                document = JsonDocument.Parse(line);
            }
            catch (JsonException)
            {
                errors.Add($"line {lineNumber}: not valid JSON");
                continue;
            }

            using (document)
            {
                var root = document.RootElement;

                if (root.TryGetProperty("export", out var export))
                {
                    sawTrailer = true;
                    trailer = ReadTrailer(export, lineNumber, errors);
                    continue;
                }

                var exported = ReadEvent(root, lineNumber, errors);

                if (exported is not null)
                {
                    events.Add(exported);
                }
            }
        }

        if (!sawTrailer)
        {
            errors.Add("the export has no trailer line: it was cut off before the end");
        }

        CheckLinks(events, expectedPreviousHash, errors, notes);
        CheckTrailer(events, trailer, errors);

        var summary = BuildSummary(events, trailer, notes);

        return new VerificationResult(events.Count, errors, summary);
    }

    private static ExportedEvent? ReadEvent(JsonElement root, int line, List<string> errors)
    {
        try
        {
            var id = Guid.Parse(Required(root, "id"));
            var occurredAt = DateTime.ParseExact(
                Required(root, "occurredAt"),
                TimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            var type = Required(root, "type");
            var outcome = Enum.Parse<AuditOutcome>(Required(root, "outcome"));
            var sequence = root.GetProperty("sequence").GetInt64();
            var previousHash = Required(root, "previousHash");
            var hash = Required(root, "hash");

            var computed = AuditChainHash.Compute(
                sequence,
                previousHash,
                id,
                occurredAt,
                type,
                outcome,
                OptionalGuid(root, "actorUserId"),
                OptionalGuid(root, "actorClientId"),
                Optional(root, "ipAddress"),
                Optional(root, "targetType"),
                Optional(root, "targetId"),
                Optional(root, "details"));

            if (!string.Equals(computed, hash, StringComparison.Ordinal))
            {
                errors.Add($"line {line}: event {id} (sequence {sequence}) does not match its hash; the line was changed");
            }

            return new ExportedEvent(line, sequence, previousHash, hash);
        }
        catch (Exception exception) when (exception is FormatException or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            errors.Add($"line {line}: not an audit event ({exception.GetType().Name}: {exception.Message})");

            return null;
        }
    }

    private static Trailer? ReadTrailer(JsonElement export, int line, List<string> errors)
    {
        try
        {
            var head = export.GetProperty("chainHead");

            return new Trailer(
                Optional(export, "type"),
                export.GetProperty("count").GetInt64(),
                export.GetProperty("unsealedEvents").GetInt64(),
                OptionalLong(export, "firstSequence"),
                OptionalLong(export, "lastSequence"),
                head.ValueKind == JsonValueKind.Null ? null : head.GetProperty("sequence").GetInt64(),
                head.ValueKind == JsonValueKind.Null ? null : Required(head, "hash"));
        }
        catch (Exception exception) when (exception is FormatException or KeyNotFoundException or InvalidOperationException)
        {
            errors.Add($"line {line}: the trailer is malformed ({exception.GetType().Name}: {exception.Message})");

            return null;
        }
    }

    private static void CheckLinks(
        List<ExportedEvent> events,
        string? expectedPreviousHash,
        List<string> errors,
        List<string> notes)
    {
        ExportedEvent? previous = null;
        var gaps = 0;

        foreach (var current in events)
        {
            if (previous is null)
            {
                if (expectedPreviousHash is not null && current.PreviousHash != expectedPreviousHash)
                {
                    errors.Add($"line {current.Line}: the first event does not continue from the given previous hash");
                }

                if (current.Sequence == 1 && current.PreviousHash != AuditChainHash.Genesis)
                {
                    errors.Add($"line {current.Line}: sequence 1 does not start from the genesis hash");
                }
            }
            else if (current.Sequence <= previous.Sequence)
            {
                errors.Add($"line {current.Line}: sequence {current.Sequence} does not follow sequence {previous.Sequence}; the lines are out of order");
            }
            else if (current.Sequence == previous.Sequence + 1)
            {
                if (current.PreviousHash != previous.Hash)
                {
                    errors.Add($"line {current.Line}: sequence {current.Sequence} does not link to sequence {previous.Sequence}; an event was removed or changed");
                }
            }
            else
            {
                gaps++;
            }

            previous = current;
        }

        if (gaps > 0)
        {
            notes.Add($"{gaps} gap(s) in the sequence numbers: events were filtered out by type, or they are outside the export (linking across a gap cannot be checked)");
        }
    }

    private static void CheckTrailer(List<ExportedEvent> events, Trailer? trailer, List<string> errors)
    {
        if (trailer is null)
        {
            return;
        }

        if (trailer.Count != events.Count)
        {
            errors.Add($"the trailer says {trailer.Count} event(s), but the file has {events.Count}; lines are missing or added");
        }

        var first = events.Count > 0 ? events[0].Sequence : (long?)null;
        var last = events.Count > 0 ? events[^1].Sequence : (long?)null;

        if (trailer.FirstSequence != first)
        {
            errors.Add($"the trailer says the first sequence is {trailer.FirstSequence?.ToString(CultureInfo.InvariantCulture) ?? "none"}, but the file starts at {first?.ToString(CultureInfo.InvariantCulture) ?? "none"}");
        }

        if (trailer.LastSequence != last)
        {
            errors.Add($"the trailer says the last sequence is {trailer.LastSequence?.ToString(CultureInfo.InvariantCulture) ?? "none"}, but the file ends at {last?.ToString(CultureInfo.InvariantCulture) ?? "none"}");
        }

        if (last is not { } lastSequence)
        {
            return;
        }

        if (trailer.HeadSequence is not { } headSequence)
        {
            errors.Add("the trailer has no chain head, but the export contains sealed events");

            return;
        }

        if (lastSequence > headSequence)
        {
            errors.Add($"the export contains sequence {lastSequence}, after the chain head at sequence {headSequence}");
        }
        else if (lastSequence == headSequence && events[^1].Hash != trailer.HeadHash)
        {
            errors.Add($"the chain head at sequence {headSequence} does not match the last event; the chain was rewritten");
        }
    }

    private static string BuildSummary(List<ExportedEvent> events, Trailer? trailer, List<string> notes)
    {
        var lines = new List<string>();

        if (events.Count == 0)
        {
            lines.Add("OK: the export contains no sealed events");
        }
        else
        {
            lines.Add(
                $"OK: {events.Count} event(s) verified, sequences {events[0].Sequence} to {events[^1].Sequence}, " +
                $"every hash matches and every link checks out");
        }

        if (trailer is not null)
        {
            lines.Add($"  not yet sealed when exported (left out): {trailer.UnsealedEvents}");
            lines.Add(trailer.HeadSequence is { } head
                ? $"  chain head at export time: sequence {head}"
                : "  chain head at export time: none");
        }

        lines.AddRange(notes.Select(note => $"  note: {note}"));

        return string.Join(Environment.NewLine, lines);
    }

    private static string Required(JsonElement element, string name)
    {
        return element.GetProperty(name).GetString() ?? throw new FormatException($"'{name}' is null");
    }

    private static string? Optional(JsonElement element, string name)
    {
        var value = element.GetProperty(name);

        return value.ValueKind == JsonValueKind.Null ? null : value.GetString();
    }

    private static Guid? OptionalGuid(JsonElement element, string name)
    {
        var value = Optional(element, name);

        return value is null ? null : Guid.Parse(value);
    }

    private static long? OptionalLong(JsonElement element, string name)
    {
        var value = element.GetProperty(name);

        return value.ValueKind == JsonValueKind.Null ? null : value.GetInt64();
    }
}

/// <summary>
///     One event line of the export, with the values the link checks need.
/// </summary>
/// <param name="Line">The line number in the file.</param>
/// <param name="Sequence">The Sequence of the link.</param>
/// <param name="PreviousHash">The hash of the previous link, as written.</param>
/// <param name="Hash">The hash of the link, as written (already checked against the event).</param>
internal sealed record ExportedEvent(int Line, long Sequence, string PreviousHash, string Hash);

/// <summary>
///     The trailer line, which the export ends with.
/// </summary>
/// <param name="Type">The Type filter of the export, or null.</param>
/// <param name="Count">The number of events written.</param>
/// <param name="UnsealedEvents">The number of events in the range that were not sealed yet, and left out.</param>
/// <param name="FirstSequence">The first Sequence written, or null.</param>
/// <param name="LastSequence">The last Sequence written, or null.</param>
/// <param name="HeadSequence">The Sequence of the chain head at export time, or null if the chain was empty.</param>
/// <param name="HeadHash">The hash of the chain head at export time, or null.</param>
internal sealed record Trailer(
    string? Type,
    long Count,
    long UnsealedEvents,
    long? FirstSequence,
    long? LastSequence,
    long? HeadSequence,
    string? HeadHash);

/// <summary>
///     The outcome of a verification.
/// </summary>
/// <param name="Events">The number of event lines read.</param>
/// <param name="Errors">The problems found; empty when the export verifies.</param>
/// <param name="Summary">What was verified, for the console.</param>
internal sealed record VerificationResult(int Events, IReadOnlyList<string> Errors, string Summary);
