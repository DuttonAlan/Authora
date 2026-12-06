# Health checks

| Endpoint | Access | Use |
|---|---|---|
| `GET /health/live` | Public | Liveness: the process answers. Never touches the database. |
| `GET /health` | Public | Readiness: only the overall status. |
| `GET /health/details` | Access Token with `authora.admin` and Permission `health.read` | Full report for monitoring. |

## Status

| Status | HTTP | Meaning |
|---|---|---|
| `Healthy` | `200` | Everything works. |
| `Degraded` | `200` | Authora works, but needs attention (see below). |
| `Unhealthy` | `503` | Authora cannot serve requests correctly. |

`/health` and `/health/live` return only `{"status": "Healthy"}`. The details are not public, because they reveal e.g. the schema version.

## Checks

| Name | `Unhealthy` when | `Degraded` when |
|---|---|---|
| `database` | The database cannot be reached. | – |
| `migrations` | Migrations are pending: the database is older than this version. | The database has migrations this version does not know: it is newer, e.g. after a rollback. |
| `signing-keys` | With automatic keys: no active key is loaded, or this instance cannot decrypt it (the Data Protection keys are missing or differ), so it cannot sign tokens. | Key files: changed key files could not be loaded; the previous keys stay in use. Automatic keys: no next key is published although the rotation of the active key is due within `PublishLead` (more than two reload intervals after it should have been), the last maintenance failed, the keys could not be read from the database, or the key files of `AdditionalKeyPaths` could not be loaded (the previously loaded files stay published). See [Rotate signing keys](../how-to/rotate-signing-keys.md). |
| `shutdown` | The instance is shutting down. | – |

## Shutdown

When the process receives `SIGTERM`, `/health` reports `Unhealthy` (`503`) at once, so a load balancer that polls it stops sending requests to the instance. The instance then stops accepting connections, completes the requests in progress and sends the emails still queued in memory, within the host's shutdown timeout (30 seconds by default, `DOTNET_SHUTDOWNTIMEOUTSECONDS`). `/health/live` stays `Healthy` until the process exits, so the orchestrator does not restart an instance that is stopping on purpose.

The instance stops listening right after `SIGTERM`, so a load balancer may not see the `503` before connections fail. Delay `SIGTERM` until it has noticed (e.g. a Kubernetes `preStop` hook that sleeps a few seconds), or let it retry failed connections on another instance. See [Run several instances](../how-to/run-several-instances.md#_4-let-instances-shut-down-cleanly).

## Details

```json
{
  "status": "Healthy",
  "durationMs": 12.4,
  "checks": [
    { "name": "database", "status": "Healthy", "description": null, "durationMs": 8.1, "data": {} },
    { "name": "migrations", "status": "Healthy", "description": "The database schema is up to date.", "durationMs": 3.2,
      "data": { "current": "20261102…", "latest": "20261102…", "pending": [], "unknown": [] } },
    { "name": "signing-keys", "status": "Healthy", "description": "ID Tokens are signed with key Iz6V….", "durationMs": 0.1, "data": {} },
    { "name": "shutdown", "status": "Healthy", "description": "The instance is running.", "durationMs": 0.0, "data": {} }
  ]
}
```
