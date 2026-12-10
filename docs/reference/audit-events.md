# Audit events

Authora records security-relevant events in the table `audit.events`. Events are only ever added: neither the API nor the admin interface can change or delete them, and a [hash chain](../explanation/audit-log-integrity.md) detects changes made in the database. The cleanup deletes them after `Authora:Cleanup:AuditRetention` (365 days by default).

## Event types

| Area | Types |
|---|---|
| Sign-in and account | `account.invitation-accepted` (an invited User chose their password, which also verified their Email, or failed: the link does not work), `account.sign-in` (succeeded, with the Session and its authentication methods in the Details, e.g. `Session … (pwd otp)`, or failed with the reason: unknown Email, wrong password, locked out, cannot sign in, wrong second factor), `account.sign-in-pending` (the password was correct and the sign-in waits for the User's second factor, or a signed-in User started a step-up at `/account/step-up`; the Details name the pending sign-in), `account.step-up` (a signed-in User completed an additional factor for their Session, which got a new token; the Details name the Session and its methods. Failed with the reason: wrong second factor, locked out), `account.locked-out` (after failed sign-ins, wrong second factors or wrong current passwords), `account.signed-out` (at `/account/logout`; the Grants approved in the Session were revoked), `account.signed-out-by-client` (RP-initiated logout; the Details name the Client and whether the User confirmed or an `id_token_hint` of the Session was sent; the Grants approved in the Session were revoked), `account.password-changed` (a User changed their own password at `/account/password`; the Details name the Session that stays valid, all others and all tokens of the User were revoked. Failed with the reason: wrong current password, locked out), `account.password-reset-requested` (someone asked for a reset link at `/account/forgot-password`; succeeded when a link was sent, with its expiry in the Details. Failed with the reason: unknown Email (without a target), the User cannot sign in, too many reset links for the address in the last hour, the email could not be sent. Recorded by the background handling of the request, with the IP address of the request that queued it), `account.password-reset` (a User set a new password with a reset link; all Sessions and tokens of the User were revoked and a lockout ended. Failed with the reason: unknown, expired, used or replaced link (without a target), the User cannot sign in), `account.email-verified` (a User confirmed their Email with a verification link at `/account/verify-email`. Failed with the reason: unknown, expired, used or replaced link (without a target), the User cannot sign in), `account.email-verification-requested` (a signed-in User asked for a new verification link at `/account/email-verification` and it was sent, with its expiry in the Details. Failed with the reason: too many links in the last hour, also when the link for a changed Email at `/account/email` was held back, the email could not be sent), `account.profile-updated` (a User changed their First or Last Name or their language at `/account`; the Details name the changed fields, e.g. `Fields: First Name` or `Fields: Language (de)`, `browser` when the pages follow the browser again), `account.email-changed` (a User changed their Email at `/account/email`; the Details name the Session and whether the new address is not verified. Failed with the reason: wrong current password, locked out, the Email is used by another User. The addresses are not recorded), `account.sign-in-code-requested` (a code to sign in was sent by email, as the first step or after the password; failed with the reason if none was sent. An unknown Email is not recorded) |
| Multi-factor authentication | `mfa.enrolled` (a User set up an authenticator app and got 10 recovery codes), `mfa.removed` (a User removed it at `/account/security/authenticator/remove`; all other Sessions and tokens ended. Failed with the reason: wrong code, locked out), `mfa.verified` (a code of the authenticator app was accepted, or failed with the reason: wrong code, code already used, wrong or already used recovery code, no app set up, secret cannot be decrypted. Recorded for the second step of a sign-in or step-up and for the removal, in addition to their own events), `mfa.recovery-code-used` (a recovery code stood in for the app or a passkey; the Details say how many are left), `mfa.recovery-codes-regenerated` (a User generated a new set; the previous codes stopped working). All have the User as their target. A reset by an administrator is `user.mfa-reset`. Codes and secrets are never recorded. |
| Passkeys | `passkey.registered` (a User registered a passkey at `/account/security/passkeys`; the Details name it with its method `hwk` or `swk` and the AAGUID of the authenticator, and how many new recovery codes the User got. Failed with the reason: malformed response, unknown, used or expired challenge, wrong origin, already registered), `passkey.renamed`, `passkey.removed` (a User removed a passkey; all other Sessions and tokens ended), `passkey.used` (a passkey was accepted for the second step of a sign-in or step-up, in addition to their own events), `passkey.failed` (a passkey response was rejected, with the reason: malformed response, unknown, used or expired challenge, not a passkey of the User, wrong signature or origin, or a signature counter that did not increase, a sign of a cloned authenticator). All have the User as their target and name the passkey by its Id. Removals by administrators are `user.passkey-removed` and `user.mfa-reset`. Public keys, challenges and responses are never recorded. |
| External sign-in | `account.sign-in` with method `fed` (a linked User signed in through an external identity provider; the Details name the Session, e.g. `Session … (fed)`, and the provider by Slug and Id. With a second factor, `account.sign-in-pending` comes first, naming the provider, and the completed sign-in has `fed otp` or similar), `account.external-sign-in-failed` (outcome `Failed`: no flow cookie or it expired, wrong `state`, an `iss` parameter of another Issuer, an error returned by the provider (its code only), no code, a Client Secret that cannot be decrypted, the token request failed, an invalid ID Token (wrong signature or unknown key, `iss`, `aud`, `azp`, expired, `iat` outside the sign-in, missing `nonce`), the provider was disabled, the account is not linked and sign-up is turned off, sign-up refused because the provider reported no verified Email or the domain (for Google: the Workspace domain `hd`) is not allowed, the account is not linked but has the Email of a User who must sign in to link it (target: that User), the pending link was completed by another User, the User cannot sign in or is locked out, a link conflicts with an existing one or arrived in another Session. The target is the User if known, otherwise the provider. Tokens, codes and the Subject at the provider are never recorded), `external-identity.linked` (an account at a provider was linked; the Details name the link, the provider and how: `via account page` when the signed-in User linked it at `/account/security/external-accounts`, `via sign-in prompt` when the account had the User's verified Email and the User then signed in with their existing methods to link it), `external-identity.unlinked` (the link was removed, `by the User` or `by an administrator`; existing Sessions stay). The last two have the User as their target. |
| Identity providers | `identity-provider.created`, `identity-provider.updated` (also when the Client Secret was set or removed, which the Details say; the secret itself is never recorded), `identity-provider.deleted`, `identity-provider.enabled`, `identity-provider.disabled`. All have the provider as their target and name its Slug. |
| Branding | `branding.updated` (product name, colors, corners, color scheme, layout, design, background pattern, whether the application is shown, or footer links; the Details list them all, links longer than 200 characters shortened), `branding.logo-changed` and `branding.background-changed` (the Details name the type and size), `branding.logo-removed`, `branding.background-removed`. All have the target `branding` with the fixed Id `00000000-0000-0000-0000-000000000001`. |
| Sign-in policy | `sign-in-policy.updated` (the Details list every setting; changes by `recover-admin` say so). The target is `sign-in-policy`. |
| Registration | `registration-policy.updated` (the Details list both settings). The target is `registration-policy`. Registrations themselves are not audited until the account is created (`user.registered`): anyone can send them without signing in, so they are only [logged](log-events.md#registration). |
| Email templates | `email-template.updated` (the texts of an email in a language were changed; the Details name the language and list the subject, button, intro and outro, `built-in` for those not changed, line breaks as `\n`, shortened to 1000 characters), `email-template.reset` (the built-in texts apply again in the language named in the Details, e.g. `Language de`). The target is `email-template` with the email as its Id, e.g. `password-reset`. Test emails are not audited, only [logged](log-events.md#email-templates). Saving the same texts again, or resetting an email that uses the built-in texts, records nothing. |
| Consents | `consent.granted` (a User approved Scopes for a third-party Client on the consent screen that their Consent did not contain yet; the Details name the Client and the added Scopes), `consent.revoked` (by the User at `/account/consents` or by an administrator; the Details name the Client, the number of revoked Grants and the Scopes). Both have the User as their target. `actorClientId` of `consent.granted` is the approved Client; of `consent.revoked` it is the Client the revocation came through, e.g. the admin interface, and empty for the account page. |
| Attacks on tokens | `oauth.authorization-code-reused`, `oauth.refresh-token-reused`, `oauth.dpop-proof-replayed` (a DPoP proof that was already accepted was sent again, at the token or pushed authorization request endpoint or with an Access Token at UserInfo or the admin API; the request was rejected. Outcome `Failed`, the Client as target; the Details name the thumbprint of the proof's key and the request, never the proof) |
| Users | `user.created` (the Details say if the User was invited by email), `user.invitation-sent` (succeeded once the mail server accepted the invitation, failed if it could not be sent), `user.registered` (a person created their own account by opening the link of a [self-registration](../how-to/allow-self-registration.md); the actor is the new User, the Details say `Active` or `Waiting for approval` and whether a password was set), `user.approved` (an administrator approved a self-registered User who waited for it), `user.provisioned` (a User was created on their first sign-in through an identity provider that allows sign-up, without a password and with the account linked; the Details name the provider, the link and the default Groups the User joined), `user.updated`, `user.deleted`, `user.activated`, `user.deactivated`, `user.unlocked`, `user.sessions-revoked`, `user.password-set`, `user.mfa-reset` (an administrator removed the authenticator app, the recovery codes and the passkeys; all Sessions and tokens ended. The Details say what was removed), `user.passkey-removed` (an administrator removed one passkey; all Sessions and tokens ended. The Details name the passkey), `user.password-reset-sent` (an administrator sent a reset link; recorded once the mail server accepted the email, or failed if it could not be sent), `user.email-verification-sent` (a verification link was sent. By an administrator: recorded once the mail server accepted the email, or failed if it could not be sent. By itself after `user.created` or a `user.updated` that changed the Email to a different address: recorded once queued, with `Sent automatically, because …` in the Details, or failed if the queue was full), `user.email-marked-verified` (an administrator marked the Email as verified), `user.role-assigned`, `user.role-removed`, `user.api-role-assigned`, `user.api-role-removed` (the Details name the API Role and its API; a denied assignment by a caller who does not hold the User's Permissions is recorded as failed) |
| Groups | `group.created`, `group.updated` (the Details name the Group and `IsReleased`, whether its Name is released to applications in the `groups` claim), `group.deleted`, `group.member-added`, `group.member-removed`, `group.role-assigned`, `group.role-removed`, `group.api-role-assigned`, `group.api-role-removed` (the Details name the API Role and its API) |
| API Roles | `api-role.created`, `api-role.updated`, `api-role.deleted` (also deletes its assignments). The target is the API Role; the Details name it and its API. |
| Roles | `role.created`, `role.updated`, `role.deleted`, `role.permission-granted`, `role.permission-revoked` |
| Scopes | `scope.created`, `scope.updated`, `scope.deleted` |
| Clients | `client.registered`, `client.updated` (the Details name the Client, whether pushed authorization requests and DPoP are required, for an API whether the resource parameter is required, the Access Token format, the maximum JWT Access Token lifetime and its Resource Identifier, and its Back-Channel Logout URI; URIs longer than 300 characters are shortened visibly), `client.deleted`, `client.enabled`, `client.disabled`, `client.redirect-uri-added`, `client.redirect-uri-removed`, `client.post-logout-redirect-uri-added`, `client.post-logout-redirect-uri-removed`, `client.scope-allowed`, `client.scope-disallowed`, `client.scope-served`, `client.scope-no-longer-served`, `client.secret-created`, `client.secret-revoked`, `client.marked-first-party`, `client.marked-third-party`, `client.token-issued` (an Access Token for the Client itself, `client_credentials`; the Details name the Grant, the expiry, whether the token is `Bearer` or `DPoP-bound to key …` with the thumbprint of the key, the audience as Client Ids, with Authora as the nil UUID `00000000-0000-0000-0000-000000000000`, or only their number beyond 10, and the Scopes), `client.pkce-made-optional`, `client.pkce-required`, `client.mfa-required`, `client.mfa-no-longer-required`, `client.backchannel-logout-failed` (Authora gave up sending a Logout Token to the Client's Back-Channel Logout URI after the last attempt, or without sending once older than `Authora:BackchannelLogout:MaxAge` or for an HTTP URI while HTTP is not allowed; outcome `Failed`, without an actor; the Details name the User, the number of attempts and the last error. The Client may still consider the User signed in) `client.updated` is also recorded when the links or the logo shown on the sign-in and consent pages change, with the Details `Homepage …, privacy policy …, terms of service …`, `Logo set: <type>, <size> bytes` or `Logo removed`. |
| Signing keys | With `Authora:Oidc:KeyManagement` set to `Automatic`: `signing-key.created` (the Details name when the key starts to sign), `signing-key.activated`, `signing-key.retired` (the Details name until when it stays published), `signing-key.removed`, `signing-key.revoked` (the Details name its state before). The target is `signing-key` with the `kid`; the Details start with the reason: `Scheduled`, `Manual` (an administrator started a rotation), `Revoked` or `Recovery` (the active key could not be decrypted). Scheduled changes have no actor. |
| Webhooks | `webhook.created`, `webhook.updated`, `webhook.enabled`, `webhook.disabled` (the Details give the reason: `Manual`, `Gone` when the endpoint answered `410 Gone`, or `TooManyFailures` after too many deliveries given up in a row; disabled automatically, without an actor), `webhook.secret-rotated`, `webhook.deleted`. All have the webhook as their target. Deliveries are not recorded, see [Rules](#rules). |
| Audit log | `audit.exported` (the Details name the range, the Area filter and the number of events written; outcome `Failed` if the export was cut off before its trailer). See [Export](#export). |
| Authora | `system.administrator-bootstrapped`, `system.administrator-recovered` (the command `recover-admin` was run on the server; the target is the administrator, the Details list the removed second factors), `system.client-bootstrapped`, `system.signing-keys-changed` (key files only: the signing key or the published keys changed), `system.audit-chain-truncated` |

## Fields

| Field | Content |
|---|---|
| `occurredAt` | Time (UTC). |
| `type` | One of the types above. |
| `outcome` | `Succeeded` or `Failed`. |
| `actorUserId`, `actorClientId` | The User and Client of the Access Token or Session that caused the event. At the token endpoint, the Client that called it. Empty for events of Authora itself. |
| `ipAddress` | The client's IP address. Behind a reverse proxy, only correct with `Authora:ForwardedHeaders`. |
| `targetType`, `targetId` | The object: `user`, `group`, `role`, `scope`, `client`, `identity-provider`, `branding`, `signing-key` or `webhook`, and its Id (`kid` for keys). |
| `details` | A short description, e.g. the name of an assigned Role. |

The Email of the acting User and the name of the acting Client are looked up when reading, so they are current and not copied into the log.

## Rules

- Changes are recorded in the same database transaction as the change itself, so an event exists if and only if the change was saved.
- Requests that change nothing (e.g. assigning a Role that is already assigned) and rejected requests record nothing, except for the cases below.
- Back-channel logout notifications are not recorded when they are queued or delivered, only when Authora gives up (`client.backchannel-logout-failed`); the event that ended the Session, e.g. `account.signed-out` or `user.sessions-revoked`, stands for the notification. Deliveries are in the [log](log-events.md#back-channel-logout).
- Failed sign-ins, failed password changes, password reset requests, reset and verification links that send or change nothing, `user.invitation-sent`, `user.password-reset-sent` and `user.email-verification-sent` (after the email is sent or queued), token reuse and admin API changes denied because they exceed the caller's rights (see [Nobody grants more than they hold](admin-api.md#nobody-grants-more-than-they-hold)) are recorded immediately, independent of other changes, with outcome `Failed`. A denied change has the type of the attempted change, e.g. `user.role-assigned`, and the reason in the Details.
- Sign-in events have the User as their *target*, because nobody is signed in yet when they occur. Search by `targetId` to see a User's sign-ins. `account.password-changed` also has the User as its target, and as its actor. So do `account.invitation-accepted`, `account.password-reset-requested`, `account.password-reset` and `account.email-verified`, without an actor, and `account.email-verification-requested`, `account.profile-updated` and `account.email-changed`, with the signed-in User as their actor.
- Webhook deliveries and their retries are not recorded: they are in the deliveries of the webhook and in the [log](log-events.md#webhooks). Changes to a webhook are. A test event is not recorded either.
- **Never recorded:** passwords, Session tokens, codes, reset and verification links and their tokens, Access and Refresh Tokens, Client Secrets, private keys. The Email of a failed sign-in or reset request for an unknown account is not recorded either, because it may be a password typed into the wrong field, or the address of someone without an account.

## Search

`GET /api/audit-events`, Permission `audit.read`. The newest events come first.

| Parameter | Matches |
|---|---|
| `type` | A type (`user.created`) or an area (`user` matches `user.*`). |
| `actorUserId` | Events caused by this User. |
| `targetType`, `targetId` | Events about this object. |
| `outcome` | `Succeeded` or `Failed`. |
| `from`, `to` | `from` ≤ time < `to`, ISO 8601 with offset, e.g. `2026-10-01T00:00:00Z`. |
| `page`, `pageSize` | Page from 1; 1 to 200 events per page, default 50. |

## Activity

`GET /api/audit-events/activity`, Permission `audit.read`. Counts the events per hour, type and outcome, e.g. for charts of sign-ins per day. The admin interface shows its overview with it.

| Parameter | Meaning |
|---|---|
| `from`, `to` | Required. `from` ≤ time < `to`, ISO 8601 with offset. `from` is rounded down to the full minute and starts the first hour; the period may be at most 92 days long. |
| `type` | Optional. A type (`account.sign-in`) or an area (`account` matches `account.*`); all events if left out. |

The hours are counted from `from`, so a client that sends its local midnight gets its own hours and can add them up into the days of its time zone, also at an offset such as +05:30 (`from=2026-11-21T00:00:00+05:30` gives hours that start at :30 UTC). `hour` is the start of the hour in UTC. Hours without events are left out:

```json
{
  "from": "2026-11-20T18:30:00Z",
  "to": "2026-12-04T18:30:00Z",
  "buckets": [
    { "hour": "2026-12-04T09:30:00Z", "type": "account.sign-in", "outcome": "Succeeded", "count": 42 },
    { "hour": "2026-12-04T09:30:00Z", "type": "account.sign-in", "outcome": "Failed", "count": 3 }
  ]
}
```

`400` if `from` or `to` is missing, `from` is not before `to`, or the period is longer than 92 days.

## Verification

`GET /api/audit-events/verification`, Permission `audit.verify`. Recomputes the hash chain from its first remaining link.

| Parameter | Description |
|---|---|
| `checkpointSequence`, `checkpointHash` | Optional. A checkpoint from log event 11001, to detect a rebuilt or cut-off chain. |

| Response member | Description |
|---|---|
| `isIntact` | `true` if the chain verifies. |
| `firstSequence`, `lastSequence`, `lastHash` | The range of the chain and the hash of its last link. |
| `eventsChecked` | Number of links checked. |
| `brokenAtSequence`, `problem` | Where and why the chain is broken, if it is. |
| `unsealedEvents` | Events older than the sealing interval plus a minute that are not in the chain. Should be `0`. |
| `checkpointMatches` | Whether the chain matches the given checkpoint; `null` without one. |

See [Check the integrity of the audit log](../how-to/verify-the-audit-log.md).

## Export

`GET /api/audit-events/export?from=…&to=…&type=…` writes the events of a range as NDJSON (`application/x-ndjson`): one JSON object per line, in the order of the chain. It needs the Permission `audit.export`. `from` must be before `to`, and the range may be at most 31 days long. `type` filters by Area as on the search page. The endpoint is limited to `Authora:RateLimiting:AuditExportPermitsPerMinute` requests per minute and client IP address.

Each event line has the fields `id`, `occurredAt`, `type`, `outcome`, `actorUserId`, `actorClientId`, `ipAddress`, `targetType`, `targetId` and `details`, which are the fields of the table above, and the chain fields `sequence`, `previousHash` and `hash`. The hash covers exactly the fields of the line, so each line can be checked on its own with the tool in `tools/audit-export-verify`, see [Check the integrity of the audit log](../how-to/verify-the-audit-log.md#export-and-verify-offline). The export does not contain the Email of the actor or the name of the actor's Client, so it can be stored without the personal data of the search page.

Events that are not sealed into the chain yet are left out. They are counted as `unsealedEvents` in the trailer, the last line:

```json
{"export":{"from":"2026-12-01T00:00:00.0000000Z","to":"2026-12-06T00:00:00.0000000Z","type":null,"count":412,"unsealedEvents":2,"firstSequence":1027,"lastSequence":1438,"chainHead":{"sequence":1438,"hash":"0d8d9a35…"}}}
```

`chainHead` is the last link of the chain when the export was written, or `null` if the chain is empty. The trailer is the last line of a complete export; an export without it was cut off. Every export is recorded as `audit.exported`, also when it was cut off.

## Webhook payload

Each delivery is a `POST` with a JSON body of the event. The headers `webhook-id`, `webhook-timestamp` and `webhook-signature` are described in [Stream audit events](../how-to/stream-audit-events.md#3-check-the-signature).

```json
{"id":"01a24acd-24ff-70a4-9708-31af53d4bf23","type":"user.role-assigned","timestamp":"2026-12-06T10:01:27.8855690Z","data":{"id":"01a24acd-24ff-70a4-9708-31af53d4bf23","occurredAt":"2026-12-06T10:01:27.8855690Z","type":"user.role-assigned","outcome":"Succeeded","actorUserId":"01a24ab0-0000-7000-8000-000000000001","actorEmail":"admin@example.com","actorClientId":null,"actorClientName":null,"ipAddress":"203.0.113.7","targetType":"user","targetId":"01a24ab0-0000-7000-8000-000000000002","details":"Role editor"}}
```

- `id` is the same Id as the `webhook-id` header. It is the same for every retry of the delivery, so use it to skip duplicates.
- `type` is the type of the audit event; `timestamp` is when the message was created.
- `data` is the audit event, with the actor's Email and the name of its Client (`actorEmail`, `actorClientName`) looked up when the message is sent. Unlike the export, it contains personal data.
- A test event has the type `webhook.test`, and its `data` describes the test instead of an audit event.
