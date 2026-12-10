# Metrics and traces

Authora exports metrics, traces and optionally logs through OpenTelemetry (OTLP) when `Authora:Telemetry:Enabled` is set. This page lists every instrument and span. To turn it on and connect a monitoring system, see [Monitor Authora](../how-to/monitor-authora.md); the settings are in the [configuration reference](configuration.md#metrics-and-traces).

Authora's own instruments and spans use plain `System.Diagnostics` in Authora.Core, the Meter and the ActivitySource are both named `Authora`. Only Authora.Api references the OpenTelemetry SDK. There is no Prometheus scrape endpoint: an OpenTelemetry Collector converts OTLP to Prometheus, so no unauthenticated metrics endpoint sits on the public listener.

## What is never recorded

Metric tags and span attributes never contain User Ids, Emails, names, IP addresses, Client Secrets, passwords, codes, tokens, Session Ids or DPoP keys.

- **Metric tags** only take values from small fixed sets, listed below. Client Ids are not metric tags either, because every Client would add series.
- **Span attributes** may contain Client Ids (`oauth.client_id`), which name an application, not a person. OAuth errors appear as their code (`invalid_grant`), never with their `error_description`.
- **Requests**: the spans of incoming and outgoing HTTP requests carry the route template (`http.route`, e.g. `api/users/{id}`) but not the path, which can contain a User Id, nor the full URL of an outgoing request, the query string or the address of the caller; they are removed from every span when it ends, also from one of a request that failed. Requests to `/health`, `/health/live` and `/health/details` are not traced.
- **Database**: the spans of Npgsql carry the SQL text with parameter placeholders; Authora's queries pass every value as a parameter, and parameter values are not recorded.
- **Logs**, if exported, contain the same messages as the console logs, see [Log events](log-events.md): Ids of Users, Sessions and Clients, but no secrets.

## Metrics

### Meter `Authora`

Counters are monotonic; a Prometheus exporter adds `_total` to their names and replaces dots with underscores, e.g. `authora_sign_ins_total`.

| Instrument | Type | Unit | Tags | Meaning |
|---|---|---|---|---|
| `authora.sign_ins` | Counter | `{sign_in}` | `result`, `method` | Sign-ins at `/account/login`, through an external identity provider, and their completion with a second factor. |
| `authora.second_factors` | Counter | `{verification}` | `method`, `result` | Verifications of a second factor: at sign-in, at a step-up, and when confirming the removal of the authenticator app. |
| `authora.lockouts` | Counter | `{lockout}` | – | Users locked out after `Authora:SignIn:MaxFailedAttempts` failures. |
| `authora.tokens.issued` | Counter | `{token}` | `grant_type`, `token_type`, `format`, `dpop` | Tokens issued by `POST /oauth/token`. One request counts each token it returns. |
| `authora.token.errors` | Counter | `{error}` | `endpoint`, `error` | OAuth error responses. |
| `authora.token.reuse_detected` | Counter | `{event}` | `kind` | Reused Authorization Codes and Refresh Tokens (the Grant is revoked) and replayed DPoP proofs. |
| `authora.rate_limit.rejections` | Counter | `{request}` | `policy` | Requests answered with `429 Too Many Requests`. |
| `authora.backchannel_logout.deliveries` | Counter | `{notification}` | `result` | Back-channel logout notifications processed, once per run that processes them. |
| `authora.webhook.deliveries` | Counter | `{delivery}` | `result` | Webhook deliveries: once per attempt, see the `result` values below. |
| `authora.email.sent` | Counter | `{email}` | `purpose`, `result` | Emails Authora tried to send through SMTP. |
| `authora.audit.unsealed_events` | Gauge | `{event}` | – | Audit events not yet sealed into the hash chain: the backlog of the sealing. Read from the database at most once a minute. |
| `authora.sessions.active` | Gauge | `{session}` | – | Sessions that are not revoked, expired or idle for longer than `Authora:SignIn:SessionIdleTimeout`. Read from the database at most once a minute. |

The gauges are read in the background when they are collected, so they report nothing in the first export after startup, and nothing while the database cannot be read (log event 26001). With several instances, every instance reports the same database-wide value; aggregate them with `max`, not `sum`.

Tag values:

| Tag | Instruments | Values |
|---|---|---|
| `result` | `authora.sign_ins` | `succeeded` (a Session started), `failed` (unknown Email, wrong password, a User who cannot sign in, a wrong second factor, a refused sign-up through a provider), `locked_out` (the User is locked out), `pending_second_factor` (the first factor was correct, a second factor follows; its completion counts again as `succeeded`, `failed` or `locked_out`) |
| `method` | `authora.sign_ins` | `password`, `external`, `email_code`, `passkey` (the first factor) |
| `method` | `authora.second_factors` | `totp`, `recovery_code`, `passkey` |
| `result` | `authora.second_factors`, `authora.email.sent` | `succeeded`, `failed` |
| `grant_type` | `authora.tokens.issued` | `authorization_code`, `refresh_token`, `client_credentials` |
| `token_type` | `authora.tokens.issued` | `access_token`, `refresh_token`, `id_token` |
| `format` | `authora.tokens.issued` | `opaque`, `jwt` (Access Tokens for an API with JWT Access Tokens, and ID Tokens) |
| `dpop` | `authora.tokens.issued` | `true` (bound to a key with DPoP), `false` |
| `result` | `authora.webhook.deliveries` | `delivered`, `failed` (a retry follows), `given_up` (Authora stops trying) |
| `endpoint` | `authora.token.errors` | `token`, `authorize`, `par`, `introspect`, `revoke` |
| `error` | `authora.token.errors` | The OAuth error code, e.g. `invalid_grant`, `invalid_client`, `access_denied`, `login_required`, `use_dpop_nonce`; see [OAuth endpoints](oauth-endpoints.md). At `authorize`, also the errors sent to the Client for `prompt=none` and when the User denies consent. |
| `kind` | `authora.token.reuse_detected` | `authorization_code`, `refresh_token`, `dpop_proof` |
| `policy` | `authora.rate_limit.rejections` | `sign-in`, `external-sign-in`, `token`, `introspection`, `password-reset`, `email-verification`, `registration`, `audit-export`, see [Rate limits](configuration.md#rate-limits) |
| `result` | `authora.backchannel_logout.deliveries` | `delivered`, `failed` (retried later), `given_up` (the last attempt failed, or the notification was too old or its URI no longer allowed; recorded as `client.backchannel-logout-failed`), `dropped` (the Client no longer has a Back-Channel Logout URI) |
| `purpose` | `authora.email.sent` | `password_reset`, `email_verification`, `invitation`, `password_changed`, `password_was_reset`, `email_changed`, `sign_in_code`, `registration`, `already_registered`, `account_approved`, `test` (a test email from the email templates) |

### Built-in meters

Exported next to `Authora`, with the instruments their libraries define:

| Meter | Examples |
|---|---|
| `Microsoft.AspNetCore.Hosting` | `http.server.request.duration` by `http.route` and `http.response.status_code`, `http.server.active_requests` |
| `Microsoft.AspNetCore.Server.Kestrel` | `kestrel.active_connections`, `kestrel.tls_handshake.duration` |
| `Microsoft.AspNetCore.RateLimiting` | `aspnetcore.rate_limiting.requests` by policy and result |
| `System.Net.Http` | `http.client.request.duration` of the requests to identity providers and Back-Channel Logout URIs |
| `Npgsql` | Command durations and the usage of the connection pool |
| `System.Runtime` | Garbage collection, heap size, thread pool, exceptions |

## Traces

### Spans of Authora

ActivitySource `Authora`. The spans of the database and HTTP requests a span makes are its children.

| Span | Where | Attributes |
|---|---|---|
| `IssueToken` | `POST /oauth/token` | `oauth.grant_type` (only `authorization_code`, `refresh_token` or `client_credentials`), `oauth.client_id` (once the Client is authenticated), `authora.result` (`succeeded`, `failed`), `oauth.error` |
| `Authorize` | `/oauth/authorize` | `oauth.client_id` (once the request is valid), `authora.result` (`code_issued`, `sign_in_required`, `step_up_required`, `enrollment_required`, `consent_required`, `error`, `request_used`), `oauth.error` |
| `SignIn` | `POST /account/login` | `authora.sign_in.method` (`password`), `authora.result` (as `result` of `authora.sign_ins`) |
| `CompleteSignIn` | `POST /account/second-factor`, step-up | `authora.result` (`signed_in`, `stepped_up`, `wrong_response`, `locked_out`, `expired`) |
| `ExternalSignInCallback` | Return from an external identity provider | `authora.result` (`signed_in`, `pending_second_factor`, `not_linked`, `link_required`, `linked`, `already_linked`, `link_conflict`, `failed`) |
| `BackchannelLogoutDelivery` | One Logout Token to one Client | `oauth.client_id`, `authora.result` (as `result` of `authora.backchannel_logout.deliveries`) |
| `AuditChainSeal` | A batch of audit events sealed into the hash chain | `authora.audit.sealed_events` |
| `ExpiredDataCleanup` | A run of the cleanup | `authora.result` (`cleaned`, `skipped` because another instance is running it) |

A span with `oauth.error` has the status `Error` with the error code as its description.

### Instrumentation

| Source | Spans |
|---|---|
| ASP.NET Core | One span per incoming request, named after the method and route. Not for `/health`. |
| HttpClient | Requests to identity providers (discovery, keys, tokens) and Back-Channel Logout URIs. |
| Npgsql | One span per database command, with the SQL text. |

Spans of database queries and HTTP requests that belong to no request and no span of Authora, such as the polls of the background services, are not recorded.

### Sampling and trace context

The sampler is parent-based: a span that starts a trace is recorded with the probability `Authora:Telemetry:TraceSampleRatio`; every other span follows its parent.

The `traceparent`, `tracestate` and `baggage` headers of incoming requests are ignored unless `Authora:Telemetry:TrustIncomingTraceContext` is set, so a caller cannot choose the trace Id, join a trace of its own, or force sampling. Turn it on only behind a gateway of the same deployment that starts traces. Outgoing requests carry `traceparent` either way.

## Resource

| Attribute | Value |
|---|---|
| `service.name` | `authora`, or `OTEL_SERVICE_NAME` |
| `service.version` | The version of Authora, e.g. `0.6.0` |
| `service.instance.id` | A random Id per process, so the instances of a deployment can be told apart (see [Run several instances](../how-to/run-several-instances.md)) |

`OTEL_RESOURCE_ATTRIBUTES` adds attributes or overrides these.
