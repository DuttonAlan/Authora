# Monitor Authora

This guide shows how to send Authora's metrics and traces to your monitoring through OpenTelemetry: Prometheus and Grafana, Jaeger, an OpenTelemetry Collector or a hosted APM. Every instrument and span is listed in [Metrics and traces](../reference/telemetry.md).

Authora exports only OTLP. It has no Prometheus scrape endpoint, so no unauthenticated metrics endpoint sits on its public listener; an OpenTelemetry Collector receives OTLP and offers Prometheus a scrape endpoint inside your network.

## 1. Turn it on

Telemetry is off by default. Turn it on and name the OTLP receiver with the standard OpenTelemetry variables:

```sh
Authora__Telemetry__Enabled=true
OTEL_EXPORTER_OTLP_ENDPOINT=http://otel-collector:4317
# Optional:
OTEL_EXPORTER_OTLP_PROTOCOL=grpc            # or http/protobuf (then usually port 4318)
OTEL_EXPORTER_OTLP_HEADERS=Authorization=Bearer%20…   # for a hosted backend
OTEL_RESOURCE_ATTRIBUTES=deployment.environment.name=production
```

Metrics and traces are exported by default; turn either off with `Authora__Telemetry__Metrics=false` or `Authora__Telemetry__Traces=false`. To export the logs through OTLP too, with the trace and span Ids attached, set `Authora__Telemetry__Logs=true`; the console logs stay as they are.

The service name is `authora` unless `OTEL_SERVICE_NAME` sets another; each process gets a random `service.instance.id`, so the instances of a [deployment with several instances](run-several-instances.md) are told apart. All settings are in the [configuration reference](../reference/configuration.md#metrics-and-traces).

## 2. Decide about sampling and trace context

- **`Authora__Telemetry__TraceSampleRatio`** (default `1.0`) records that share of the traces. Lower it under heavy load, e.g. `0.1`.
- **`Authora__Telemetry__TrustIncomingTraceContext`** (default `false`): by default every request starts a new trace, whatever `traceparent` header it brings, so outside callers cannot choose trace Ids or force sampling. Turn it on only if a gateway of your own starts the traces and strips the header from outside requests.

## 3. Run a Collector

A Collector that offers the metrics to Prometheus and sends the traces to Jaeger, as in [`examples/telemetry/otel-collector.yaml`](../../examples/telemetry/otel-collector.yaml):

```yaml
receivers:
  otlp:
    protocols:
      grpc:
        endpoint: 0.0.0.0:4317
      http:
        endpoint: 0.0.0.0:4318

processors:
  batch: {}

exporters:
  prometheus:
    endpoint: 0.0.0.0:8889     # scraped by Prometheus; keep it inside your network
  otlp/jaeger:
    endpoint: jaeger:4317
    tls:
      insecure: true

service:
  pipelines:
    metrics:
      receivers: [otlp]
      processors: [batch]
      exporters: [prometheus]
    traces:
      receivers: [otlp]
      processors: [batch]
      exporters: [otlp/jaeger]
```

Use the `contrib` distribution of the Collector (`otel/opentelemetry-collector-contrib`), which contains the Prometheus exporter. Let Prometheus scrape the Collector with `honor_labels: true`, so `job` and `instance` stay the service name and the instance of Authora ([`examples/telemetry/prometheus.yml`](../../examples/telemetry/prometheus.yml)).

In Prometheus, the names have underscores, counters end in `_total` and durations in their unit, e.g. `authora_sign_ins_total`, `authora_audit_unsealed_events` and `http_server_request_duration_seconds`.

### Try it locally

The Docker Compose stack of the [Getting started](../tutorials/getting-started.md) tutorial has a `telemetry` profile with a Collector, Prometheus and Jaeger:

```sh
AUTHORA_TELEMETRY=true docker compose --profile telemetry up --build
```

Prometheus is at <http://localhost:9090> (with the example alerts under *Alerts*), Jaeger at <http://localhost:16686> (service `authora`).

## 4. Watch these

| Question | PromQL |
|---|---|
| Sign-ins per minute by result | `sum by (result) (rate(authora_sign_ins_total[5m])) * 60` |
| Share of failed sign-ins | `sum(rate(authora_sign_ins_total{result="failed"}[5m])) / sum(rate(authora_sign_ins_total[5m]))` |
| Tokens issued per second by grant type | `sum by (grant_type) (rate(authora_tokens_issued_total{token_type="access_token"}[5m]))` |
| OAuth errors by endpoint and code | `sum by (endpoint, error) (rate(authora_token_errors_total[5m]))` |
| Requests rejected by the rate limits | `sum by (policy) (rate(authora_rate_limit_rejections_total[5m]))` |
| Active Sessions | `max(authora_sessions_active)` |
| 95th percentile of the token endpoint's duration | `histogram_quantile(0.95, sum by (le) (rate(http_server_request_duration_seconds_bucket{http_route="oauth/token"}[5m])))` |

The gauges `authora.sessions.active` and `authora.audit.unsealed_events` are read from the database, so every instance reports the same value: aggregate them with `max`, not `sum`.

## 5. Alert on these

[`examples/telemetry/alerts.yml`](../../examples/telemetry/alerts.yml) contains these rules for Prometheus; adjust the thresholds to your traffic:

| Alert | Expression | Why |
|---|---|---|
| Failed sign-ins | `sum(rate(authora_sign_ins_total{result="failed"}[5m])) > 1` for 10 minutes | Password guessing or credential stuffing across many accounts. |
| Lockouts | `sum(increase(authora_lockouts_total[15m])) > 5` | Guessing against particular Users. |
| Token reuse | `sum by (kind) (increase(authora_token_reuse_detected_total[5m])) > 0` | A stolen Authorization Code or Refresh Token (its Grant was revoked) or a replayed DPoP proof. Look up the audit events `oauth.authorization-code-reused`, `oauth.refresh-token-reused` and `oauth.dpop-proof-replayed`. |
| Back-channel logout given up | `sum(increase(authora_backchannel_logout_deliveries_total{result="given_up"}[15m])) > 0` | A Client was not told that a Session ended; see [Receive back-channel logout](receive-back-channel-logout.md). |
| Unsealed audit backlog | `max(authora_audit_unsealed_events) > 1000` for 10 minutes | The hash chain of the audit log falls behind; see [Check the integrity of the audit log](verify-the-audit-log.md). |

Keep alerting on the [log events worth alerting on](../reference/log-events.md#events-worth-alerting-on) as well: the logs cover events, such as a signing key that cannot be decrypted, that have no metric.

## What is not sent

No User Ids, Emails, IP addresses, Client Secrets, codes or tokens appear in metric tags or span attributes; the spans of requests carry the route template, not the path or the query string. Details are in [Metrics and traces](../reference/telemetry.md#what-is-never-recorded). Logs exported with `Authora__Telemetry__Logs` contain the same as the console logs, including the Ids of Users and Clients, so send them only where your logs may go.
