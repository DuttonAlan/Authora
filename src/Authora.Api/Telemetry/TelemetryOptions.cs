// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Api.Telemetry;

/// <summary>
///     Switches for the export of metrics, traces and logs through OpenTelemetry (OTLP), bound from the section
///     <see cref="SectionName"/>.
/// </summary>
/// <remarks>
///     Where to send them, and how, is configured with the standard environment variables of OpenTelemetry, which the
///     SDK reads itself: <c>OTEL_EXPORTER_OTLP_ENDPOINT</c>, <c>OTEL_EXPORTER_OTLP_PROTOCOL</c>,
///     <c>OTEL_EXPORTER_OTLP_HEADERS</c>, <c>OTEL_SERVICE_NAME</c> (defaults to <see cref="DefaultServiceName"/>) and
///     <c>OTEL_RESOURCE_ATTRIBUTES</c>.
/// </remarks>
public sealed class TelemetryOptions
{
    /// <summary>
    ///     The configuration section of the settings.
    /// </summary>
    public const string SectionName = "Authora:Telemetry";

    /// <summary>
    ///     The service name, unless <c>OTEL_SERVICE_NAME</c> or <c>OTEL_RESOURCE_ATTRIBUTES</c> sets another.
    /// </summary>
    public const string DefaultServiceName = "authora";

    /// <summary>
    ///     Turns on the OpenTelemetry SDK and the OTLP exporter. Defaults to <see langword="false"/>: nothing is sent
    ///     anywhere.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    ///     Exports metrics, when <see cref="Enabled"/>. Defaults to <see langword="true"/>.
    /// </summary>
    public bool Metrics { get; set; } = true;

    /// <summary>
    ///     Exports traces, when <see cref="Enabled"/>. Defaults to <see langword="true"/>.
    /// </summary>
    public bool Traces { get; set; } = true;

    /// <summary>
    ///     Exports logs through OTLP too, with the trace and span Ids, when <see cref="Enabled"/>. The console logging
    ///     stays as it is. Defaults to <see langword="false"/>.
    /// </summary>
    public bool Logs { get; set; }

    /// <summary>
    ///     The share of traces that start in Authora and are recorded, from 0 to 1. A span with a trusted parent (see
    ///     <see cref="TrustIncomingTraceContext"/>) follows the decision of its parent. Defaults to 1, every trace.
    /// </summary>
    public double TraceSampleRatio { get; set; } = 1.0;

    /// <summary>
    ///     Continues the trace of an incoming <c>traceparent</c> header, e.g. of a gateway that is part of the same
    ///     deployment. Defaults to <see langword="false"/>: every request starts a new trace, so outside callers cannot
    ///     choose trace Ids or force sampling.
    /// </summary>
    public bool TrustIncomingTraceContext { get; set; }
}
