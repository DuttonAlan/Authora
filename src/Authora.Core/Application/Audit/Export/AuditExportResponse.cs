// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Audit.Export;

/// <summary>
///     What an export wrote.
/// </summary>
/// <param name="Count">The number of sealed events written.</param>
/// <param name="UnsealedEvents">The number of events in the range that were not sealed yet and were left out.</param>
/// <param name="FirstSequence">The Sequence of the first event written, or null if none was written.</param>
/// <param name="LastSequence">The Sequence of the last event written, or null if none was written.</param>
public sealed record AuditExportResponse(long Count, long UnsealedEvents, long? FirstSequence, long? LastSequence);
