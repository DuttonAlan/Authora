// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Telemetry;

/// <summary>
///     Log messages for metrics and traces.
/// </summary>
internal static partial class TelemetryLog
{
    [LoggerMessage(EventId = 26001, Level = LogLevel.Warning, Message = "The value of the gauge {Gauge} could not be read from the database. It is not reported until a later read succeeds.")]
    public static partial void GaugeReadFailed(this ILogger logger, string gauge, Exception exception);
}
