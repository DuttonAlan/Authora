// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Diagnostics;

using Authora.Core.Telemetry;

using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using Npgsql;

using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Authora.Api.Telemetry;

/// <summary>
///     Wires the OpenTelemetry SDK and the OTLP exporter, if <c>Authora:Telemetry:Enabled</c> is set.
/// </summary>
internal static class TelemetryServiceCollectionExtensions
{
    /// <summary>
    ///     The built-in meters exported next to <c>Authora</c>.
    /// </summary>
    public static readonly IReadOnlyList<string> BuiltInMeters =
    [
        "Microsoft.AspNetCore.Hosting",
        "Microsoft.AspNetCore.Server.Kestrel",
        "Microsoft.AspNetCore.RateLimiting",
        "System.Net.Http",
        "Npgsql",
        "System.Runtime"
    ];

    // Attributes of the ASP.NET Core and HttpClient spans that can contain personal data: the path can contain a User
    // Id (e.g. /api/users/{id}), the full URL of an outgoing request (e.g. a Back-Channel Logout URI) its path, and the
    // address is the IP address of the caller. The route template (http.route) stays. The query string is redacted by
    // the instrumentation and removed here too.
    internal static readonly string[] RemovedRequestAttributes =
    [
        "url.full",
        "url.path",
        "url.query",
        "client.address",
        "client.port",
        "network.peer.address",
        "network.peer.port"
    ];

    /// <summary>
    ///     Binds and validates <see cref="TelemetryOptions"/>, keeps outside callers from choosing trace Ids unless
    ///     <see cref="TelemetryOptions.TrustIncomingTraceContext"/> is set, and registers the OpenTelemetry SDK with the
    ///     OTLP exporter if <see cref="TelemetryOptions.Enabled"/> is set.
    /// </summary>
    /// <param name="services">The services of the application.</param>
    /// <param name="configuration">The configuration with the section <see cref="TelemetryOptions.SectionName"/>.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddAuthoraTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelemetryOptions>()
            .Bind(configuration.GetSection(TelemetryOptions.SectionName))
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<TelemetryOptions>, TelemetryOptionsValidator>());

        // Read now, because it decides what is registered; validated at startup like all options.
        var settings = configuration.GetSection(TelemetryOptions.SectionName).Get<TelemetryOptions>() ?? new TelemetryOptions();

        if (!settings.TrustIncomingTraceContext)
        {
            // ASP.NET Core reads traceparent, tracestate and baggage of incoming requests with this propagator, also
            // without OpenTelemetry, e.g. for the TraceId of log scopes. HttpClient injects with its own, static one.
            services.RemoveAll<DistributedContextPropagator>();
            services.AddSingleton<DistributedContextPropagator>(new OutgoingOnlyPropagator(DistributedContextPropagator.CreateDefaultPropagator()));
        }

        if (!settings.Enabled)
        {
            return services;
        }

        if (!settings.TrustIncomingTraceContext)
        {
            // The ASP.NET Core instrumentation extracts the context again with this one, unless it is the plain W3C
            // propagator. Global, so set only when the SDK is used.
            Sdk.SetDefaultTextMapPropagator(new OutgoingOnlyTextMapPropagator(
                new CompositeTextMapPropagator([new TraceContextPropagator(), new BaggagePropagator()])));
        }

        var openTelemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .Clear()
                .AddService(TelemetryOptions.DefaultServiceName, serviceVersion: AuthoraTelemetry.Version, autoGenerateServiceInstanceId: true)
                .AddTelemetrySdk()

                // Last, so OTEL_SERVICE_NAME and OTEL_RESOURCE_ATTRIBUTES override the defaults above.
                .AddEnvironmentVariableDetector());

        if (settings.Metrics)
        {
            openTelemetry.WithMetrics(metrics => metrics
                .AddMeter(AuthoraTelemetry.Name)
                .AddMeter([.. BuiltInMeters])
                .AddOtlpExporter());
        }

        if (settings.Traces)
        {
            openTelemetry.WithTracing(tracing => tracing
                .SetSampler(serviceProvider => new ParentBasedSampler(
                    new RootSpanSampler(serviceProvider.GetRequiredService<IOptions<TelemetryOptions>>().Value.TraceSampleRatio)))
                .AddSource(AuthoraTelemetry.Name)
                .AddAspNetCoreInstrumentation(options =>
                {
                    // Load balancers poll the health endpoints all the time.
                    options.Filter = context => !context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);
                })
                .AddHttpClientInstrumentation()
                .AddNpgsql()

                // Before the exporter, so every span is scrubbed when it ends, also one of a failed or cancelled request.
                .AddProcessor(new PersonalAttributeRemover())
                .AddOtlpExporter());
        }

        if (settings.Logs)
        {
            openTelemetry.WithLogging(
                logging => logging.AddOtlpExporter(),
                options => options.IncludeFormattedMessage = true);
        }

        return services;
    }

    /// <summary>
    ///     Removes the <see cref="RemovedRequestAttributes"/> from every span when it ends, whether the request got a
    ///     response, failed or was cancelled.
    /// </summary>
    internal sealed class PersonalAttributeRemover : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data)
        {
            foreach (var attribute in RemovedRequestAttributes)
            {
                data.SetTag(attribute, null);
            }
        }
    }

    /// <summary>
    ///     Decides about spans without a parent: database queries and HTTP requests outside a request or an operation of
    ///     Authora, e.g. the polls of the background services, are not recorded; all others with the configured ratio.
    /// </summary>
    /// <param name="ratio">The share of traces to record.</param>
    private sealed class RootSpanSampler(double ratio) : Sampler
    {
        private readonly TraceIdRatioBasedSampler _ratio = new(ratio);

        public override SamplingResult ShouldSample(in SamplingParameters samplingParameters)
        {
            return samplingParameters.Kind == ActivityKind.Client
                ? new SamplingResult(SamplingDecision.Drop)
                : _ratio.ShouldSample(samplingParameters);
        }
    }

    /// <summary>
    ///     Ignores the trace context of incoming requests; outgoing requests still carry it.
    /// </summary>
    /// <param name="inner">The propagator for outgoing requests.</param>
    private sealed class OutgoingOnlyPropagator(DistributedContextPropagator inner) : DistributedContextPropagator
    {
        public override IReadOnlyCollection<string> Fields => inner.Fields;

        public override void Inject(Activity? activity, object? carrier, PropagatorSetterCallback? setter)
        {
            inner.Inject(activity, carrier, setter);
        }

        public override void ExtractTraceIdAndState(object? carrier, PropagatorGetterCallback? getter, out string? traceId, out string? traceState)
        {
            traceId = null;
            traceState = null;
        }

        public override IEnumerable<KeyValuePair<string, string?>>? ExtractBaggage(object? carrier, PropagatorGetterCallback? getter)
        {
            return null;
        }
    }

    /// <summary>
    ///     The OpenTelemetry counterpart of <see cref="OutgoingOnlyPropagator"/>.
    /// </summary>
    /// <param name="inner">The propagator for outgoing requests.</param>
    private sealed class OutgoingOnlyTextMapPropagator(TextMapPropagator inner) : TextMapPropagator
    {
        public override ISet<string>? Fields => inner.Fields;

        public override void Inject<T>(PropagationContext context, T carrier, Action<T, string, string> setter)
        {
            inner.Inject(context, carrier, setter);
        }

        public override PropagationContext Extract<T>(PropagationContext context, T carrier, Func<T, string, IEnumerable<string>?> getter)
        {
            return context;
        }
    }
}
