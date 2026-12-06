# Stream audit events to your systems

Webhooks send each audit event to an HTTPS endpoint you run, e.g. a SIEM or a log pipeline, as soon as Authora has recorded it. Every request is signed, failed deliveries are retried, and a webhook whose endpoint stays down is disabled instead of filling the queue. This guide sets one up. The exact settings and events are in the reference: [Admin API](../reference/admin-api.md#webhooks), [Audit events](../reference/audit-events.md#webhook-payload) and [Configuration](../reference/configuration.md#webhooks).

For archiving and for proving that nothing was changed, use the export instead, see [Check the integrity of the audit log](verify-the-audit-log.md#export-and-verify-offline).

## 1. Create the webhook

You need the Permission `webhooks.manage`. Only an administrator can give it to a Role, because a webhook can send the e-mail addresses and IP addresses in the audit log to any URL.

In the admin interface, open **Settings** → **Webhooks** and choose **New webhook**. Or call the admin API:

```sh
curl -sS -X POST https://auth.example.com/api/webhooks \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"name":"SIEM","url":"https://siem.example.com/authora","eventTypes":["user.*","client.*"],"outcome":null}'
```

- **Endpoint URL** must start with `https://`, and must not point into a private, loopback or link-local network. Authora does not follow redirects, so use the final address.
- **Event types** select what is sent. Use an exact type such as `client.created`, or a whole area with a trailing `.*` such as `user.*`. Leave the list empty for every event. The types are listed in [Audit events](../reference/audit-events.md#event-types).
- **Outcome** limits the webhook to successful or failed events. Failed sign-ins are the usual reason to choose *Failed only*.

The response contains the **signing secret** (`whsec_…`) once. Store it in your receiver's configuration. It cannot be shown again; if it is lost, rotate it (step 3).

A webhook receives only events that occurred after it was created. Events from before are not sent, so they must be exported separately.

## 2. Verify the receiver

Choose **Send test event** on the webhook's page, or call `POST /api/webhooks/{id}/test`. The test is not stored in the delivery history. The response reports the HTTP status your endpoint answered, so you can see at once whether the URL, the TLS certificate and the signature check work.

## 3. Check the signature

Every request has these headers, as defined by [Standard Webhooks](https://www.standardwebhooks.com/):

| Header | Content |
|---|---|
| `webhook-id` | A unique Id of the message. The same Id is in the body as `id`. |
| `webhook-timestamp` | Seconds since 1970 (UTC) when the message was signed. |
| `webhook-signature` | One or more signatures, separated by spaces, each `v1,` followed by the base64 HMAC-SHA256. |

The signed content is `webhook-id`, a dot, `webhook-timestamp`, a dot and the raw body, exactly as received. The key is the secret without its `whsec_` prefix, base64-decoded. Python:

```python
import base64, hashlib, hmac, time

def verify(secret: str, msg_id: str, timestamp: str, body: bytes, signatures: str) -> bool:
    if abs(time.time() - int(timestamp)) > 300:   # reject replays older than five minutes
        return False
    key = base64.b64decode(secret.removeprefix("whsec_"))
    signed = f"{msg_id}.{timestamp}.".encode() + body
    expected = "v1," + base64.b64encode(hmac.new(key, signed, hashlib.sha256).digest()).decode()
    return any(hmac.compare_digest(expected, sig) for sig in signatures.split(" "))
```

Check the signature before you parse the body, and use the body as it was received, not re-serialized JSON.

Deliveries are **at least once**: after a timeout, the same message can arrive again with the same `webhook-id`. Store the Ids you have processed and skip repeats. Deliveries also run in parallel, so events can arrive out of order; sort by `data.occurredAt` if the order matters.

## 4. Rotate the secret

Choose **Rotate secret**. The new secret is shown once. For **24 hours** every request carries two signatures, one for the old secret and one for the new one, so you can switch your receiver without losing deliveries:

1. Store the new secret in the receiver.
2. Check that deliveries are accepted (the test event uses the new secret too).
3. After 24 hours the old signature is dropped; the receiver only needs the new secret.

A second rotation during the overlap also drops the secret from before the first rotation at once, so rotate again only after the receiver has switched.

## What happens when an endpoint fails

Authora retries each delivery after a failure, with growing delays:

- A delivery counts as successful only for a `2xx` status within the timeout (5 seconds by default). Redirects are not followed, so a `3xx` also counts as failed.
- The first retry follows 10 seconds after the failure; the delay doubles each time, up to one hour. With the defaults, a delivery gets 10 attempts, which take about 85 minutes.
- An event that is more than a day old when it is attempted is given up, even with attempts left (`Authora:Webhooks:MaxAge`).
- An endpoint that answers `410 Gone` disables the webhook at once. Reason: *endpoint gone*.
- After 50 deliveries in a row were given up, the webhook is disabled. Reason: *too many failures*. Deliveries that succeed reset the count.

A disabled webhook sends nothing; its pending deliveries are given up as they come due. Fix the endpoint, then choose **Enable**. Enabling it again sends only the events that occur from then on: events from the disabled period are not delivered, even if they were still waiting. The webhook page lists the last deliveries with their status code or error, so you can see what the receiver answered. Every disabling is recorded in the audit log as `webhook.disabled`.

## Limits and things to know

- Deliveries are kept for the cleanup retention (`Authora:Cleanup:AuditRetention`, 365 days by default) and then removed.
- Authora sends to the URL you give and signs every request, but it cannot tell whether the receiver is the one you intended. Keep the secret private, and use an endpoint you operate.
- Every instance of Authora runs the delivery; the claims on the outbox keep them from sending the same event twice. See [Run several instances](run-several-instances.md).
- With the defaults, Authora delivers within about 5 seconds of recording an event, plus the time it takes the endpoint to answer.
