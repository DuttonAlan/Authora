# Changelog

All notable changes to Authora are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and Authora uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html). Before 1.0, minor versions may contain breaking changes; they are listed under *Changed* or *Removed*.

## [Unreleased]

### Upgrading

- Apply the new migration `AutomaticSigningKeys` (see [Upgrade Authora](docs/how-to/upgrade-authora.md)). Key files stay the default and keep working unchanged.
- The new Permissions `signing-keys.read` and `signing-keys.rotate` are created at startup and given to the `admin` Role.
- Apply the new migration `Webhooks`. The new Permissions `audit.export`, `webhooks.read` and `webhooks.manage` are created at startup and given to the `admin` Role. Only administrators can grant `webhooks.manage`.
- Introspection has its own rate limit, `Authora:RateLimiting:IntrospectionPermitsPerMinute` (6000). If you raised `TokenPermitsPerMinute` for an API that introspects tokens, set the new setting instead.

- Apply the new migration `KnownDevices`.
- Apply the new migrations `AddBrandingDesign` and `AddBrandingBackgroundPattern`. The pages keep the default design and a plain background until you choose otherwise.
- Apply the new migration `SignInPolicy`. Sign-in works as before until you change the settings. The new Permissions `sign-in-policy.read` and `sign-in-policy.update` are created at startup and given to the `admin` Role; only administrators can grant the second one.
- **Administrators now need a second factor** (`Authora:Mfa:RequireForAdministrators` is on by default). Administrators without one set it up at their next sign-in. Scripts that call the admin API need a token from a sign-in with two factors; until then they get `403`. Set it to `false` to keep the old behaviour. Users who hold any Permission count as administrators here.

### Added

- A second design, **Box**, for the admin interface and the sign-in, consent and account pages, chosen under **Settings** → **Appearance** (`design` in `/api/branding`): square boxes drawn with thin lines and corner marks on warm paper and numbered monospace labels, in the accent color of the Branding. A background pattern for either design, plain or a faint grid (`backgroundPattern`). See [Customize the sign-in pages](docs/how-to/customize-the-sign-in-pages.md).
- The Appearance page chooses design, background, light or dark, greys, corners and layout with tiles that show each option, offers readable accent colors with one click, keeps the preview in view, and shows unsaved changes in a bar with Save and Discard.
- Choose how Users sign in, under **Security** → **Sign-in** in the admin interface or with `/api/sign-in-policy`: with a password, with a code by email, with a passkey alone, or with several of them. A second step can be required for everyone, and Users without one can get a code by email after the password. Authora refuses settings that lock you out and shows how many Users would have no way to sign in. Users who lost their only passkey get a setup link. New settings `Authora:SignIn:EmailCodeLifetime` and `Authora:SignIn:MaxEmailCodesPerHour`; audit events `sign-in-policy.updated` and `account.sign-in-code-requested`; log events 5034 – 5036, 8013, 28001 and 28002. See [Choose how Users sign in](docs/how-to/configure-sign-in.md).
- Invitations by email: create a User without a password, and they get a link (7 days, `Authora:Invitations:LinkLifetime`) to choose it themselves, which also verifies their Email. The admin interface does this by default when email delivery is configured; setting an initial password stays possible. The admin API makes `password` optional in `POST /api/users`, which now also returns `invitationSent`, and adds `POST /api/users/{id}/invitation`, `invitationPending` on Users and `emailEnabled` in `GET /api/me`. Audit events `user.invitation-sent` and `account.invitation-accepted`; log events 1016, 5032 and 5033. See [Add a User](docs/how-to/manage-users-and-access.md#add-a-user).
- The command `recover-admin <email>`, run on the server, lets an administrator back in who lost their second factor or password when no other administrator can help: it removes their second factors, ends their lockout, sessions and tokens, and prints a link to set a new password. See [Recover the only administrator](docs/how-to/require-multi-factor-authentication.md#recover-the-only-administrator). New audit event `system.administrator-recovered` and log event 1015.
- Recovery codes for Users who have only passkeys. They get them with a new passkey, or generate them under **Security** → **Recovery codes**.
- Audit log export: `GET /api/audit-events/export` writes the events of a range (at most 31 days) as NDJSON, each line with its chain fields, and ends with a trailer that has the counts and the chain head. Events not sealed yet are left out and counted. The Permission `audit.export` and the rate limit `Authora:RateLimiting:AuditExportPermitsPerMinute` apply; each export is recorded as `audit.exported`. The admin interface has an **Export** button on the audit log. See [Audit events](docs/reference/audit-events.md#export).
- Offline verification of an export with the tool `tools/audit-export-verify`, which checks every hash, the links and the trailer, and can continue from the chain head of an earlier export (`--previous-hash`). See [Check the integrity of the audit log](docs/how-to/verify-the-audit-log.md#export-and-verify-offline).
- Webhooks: HTTPS endpoints that receive the audit events you select by type and outcome, signed with Standard Webhooks headers, retried with growing delays, disabled after `410 Gone` or too many deliveries given up in a row. Secrets rotate with a 24-hour overlap. The admin API has `/api/webhooks` (Permissions `webhooks.read` and `webhooks.manage`, the latter administrators only to grant), the admin interface has **Settings** → **Webhooks**, and `authora.webhook.deliveries` counts the deliveries. Settings are under `Authora:Webhooks`. Events are queued in an outbox written with each audit event. See [Stream audit events](docs/how-to/stream-audit-events.md).
- Log events 27001 – 27007 and 27101 – 27106 for webhooks and 8011 for the cleanup of deliveries; audit events `webhook.created`, `webhook.updated`, `webhook.enabled`, `webhook.disabled`, `webhook.secret-rotated`, `webhook.deleted` and `audit.exported`.
- Automatic signing keys: with `Authora:Oidc:KeyManagement` set to `Automatic`, Authora generates its RSA keys, publishes each one `PublishLead` before it signs, rotates them every `RotationInterval` and removes retired keys after `RetainFor` (settings under `Authora:Oidc:AutomaticKeys`). The keys are stored in the database (`auth.signing_keys`) with the private part encrypted with the Data Protection keys, so every instance uses the same set; outside `Development` this mode needs `Authora:DataProtection:KeysPath`. See [Let Authora rotate keys](docs/how-to/rotate-signing-keys.md#let-authora-rotate-keys) and [Switch from key files to automatic keys](docs/how-to/rotate-signing-keys.md#switch-from-key-files-to-automatic-keys).
- Admin API `GET /api/signing-keys` (both modes), `POST /api/signing-keys/rotate` and `POST /api/signing-keys/{id}/revoke`, and the admin interface page **Settings** → **Signing keys**.
- Audit events `signing-key.created`, `signing-key.activated`, `signing-key.retired`, `signing-key.removed` and `signing-key.revoked`; log events 25001 – 25006 and 25011 – 25016; the health check `signing-keys` also covers automatic keys. The cleanup deletes removed keys after `Authora:Cleanup:AuditRetention` (log event 8010).
- Running several instances behind a load balancer, without sticky sessions and without a leader instance: a guide, [Run several instances](docs/how-to/run-several-instances.md), and a Docker Compose example with two instances behind Caddy in [`examples/several-instances`](examples/several-instances/compose.yaml).
- The readiness check `/health` reports `Unhealthy` as soon as an instance begins to shut down (new check `shutdown`), so a load balancer stops routing to it.
- Outside `Development`, Authora logs a warning at startup (24001) if `Authora:DataProtection:KeysPath` is not set, because several instances cannot share keys kept in the home directory.
- Metrics and traces through OpenTelemetry, off by default: with `Authora:Telemetry:Enabled`, Authora exports the Meter `Authora` (sign-ins, second factors, lockouts, issued tokens, OAuth errors, token reuse, rate-limit rejections, back-channel logout deliveries, emails, active Sessions, the unsealed audit backlog), the built-in ASP.NET Core, Kestrel, HttpClient, Npgsql and runtime metrics, and traces with spans for the token, authorization and sign-in flows, over OTLP, configured with the standard `OTEL_*` variables; optionally the logs too (`Authora:Telemetry:Logs`). No personal data in metric tags or span attributes, no Prometheus endpoint; incoming `traceparent` is ignored unless `Authora:Telemetry:TrustIncomingTraceContext` is set. See [Monitor Authora](docs/how-to/monitor-authora.md) and [Metrics and traces](docs/reference/telemetry.md); the Docker Compose stack has a `telemetry` profile with a Collector, Prometheus with example alerts, and Jaeger. New log event 26001.

### Changed

- Users without a password can change their email address after a recent sign-in, with their second factor if they have one. Before, they had to set a password first.
- `recover-admin` also turns password sign-in on, and the code by email after it off, if the sign-in settings would keep the administrator out.
- The admin interface shows token lifetimes, back-channel logout, pushed authorization requests, DPoP and the token settings of APIs under **Advanced**, opened when one of these features is in use. The documentation has a section of its own for advanced guides.
- Every change is tested with an upgrade from the previous release and with restored backups; releases are published only if that passes.
- `/oauth/introspect` no longer shares the rate limit of `/oauth/token`, so a busy API cannot block the sign-ins of an application on the same server.
- The release workflow publishes images only after the build, the tests and the OpenID conformance suite passed. Tests run against PostgreSQL 18.
- A stopping instance sends the emails still queued in memory and handles the queued password reset requests before it exits, within the host's shutdown timeout (30 seconds by default), instead of dropping them. Give the container more time to stop than that, e.g. `stop_grace_period: 40s` in Docker Compose. New log events 14027 – 14030.
- The cleanup of expired data runs on one instance at a time: an instance that finds a run in progress skips its own (log event 8009).
- Redesigned website homepage: a plainer, greyscale layout with frequently asked questions, and the search box only on the documentation pages (⌘K / Ctrl+K still opens it on the homepage).

### Security

- Strangers can no longer lock Users out of the browsers they normally use: a browser in which the User signed in before counts its failed attempts on its own (new cookie `__Host-authora_device`, log event 8012).
- New passwords must not be among the 10,000 most common ones. Existing passwords keep working.
- The rate limits count an IPv6 /64 network as one client. Before, changing the address within the network avoided every limit.
- Only administrators can give out `clients.manage-first-party`, which is equivalent to `admin`. Before, anyone who held it and could grant Permissions or assign Roles could pass it on.
- Setting up an authenticator app needs a step-up if the User already has another second factor, like changing passkeys. Before, a Session signed in with the password alone could add an app to an account with a passkey and replace the recovery codes.

### Fixed

- The links to accept an invitation, reset a password or verify an Email keep working if saving fails because the User was changed at the same moment, e.g. by a failed sign-in. Before, the link was used up.
- `PUT /api/users/{id}` says whether the new invitation was sent (`200` with `invitationSent`) when the Email of an invited User changes, and the admin interface shows a failure.
- Deleting a webhook or a Client during a delivery run no longer makes the other receivers get their messages again.
- A webhook whose receiver answers several deliveries with `410 Gone` is recorded as disabled once, not once per delivery.
- The verification of the audit log no longer reports missing links when the cleanup deletes old events at the same time.
- `authora.lockouts` also counts lockouts caused on the account pages.
- Too many form parameters at the OAuth endpoints return `invalid_request`, and the character U+0000 in requests to the admin API returns `400`. Before, both returned `500`.
- The admin interface limits the names of Users to 50 characters, like the server.
- The restore guide: the documented command failed halfway and mixed old and new data if the database had been upgraded after the backup. Restore into an empty database instead, and also end open email links. See [Back up and restore](docs/how-to/back-up-and-restore.md#restore).
- A token refresh that fails or is aborted before the new tokens are saved no longer uses up the Refresh Token. Before, repeating the request counted as reuse and revoked the Grant.
- Instances that start or reload the same signing keys at the same moment no longer both record `system.signing-keys-changed`.
- The local stack of `docker-compose.yml` starts again: the PostgreSQL 18 image refused the database volume at `/var/lib/postgresql/data`, which now moved to `/var/lib/postgresql`. A volume with data of the former PostgreSQL 17 image is not reused; remove it with `docker compose down -v`.
- Links in the documentation to numbered steps of other pages jump to the step again.

## [0.5.0] - 2026-12-05

### Upgrading

- Apply the eight new migrations `AudienceRestrictedAccessTokens`, `JwtAccessTokens`, `ApiRolesAndReleasedGroups`, `PushedAuthorizationRequests`, `SenderConstrainedTokensWithDpop`, `Branding`, `BrandingLayoutAndClientPresentation` and `BrandingVisibility` (see [Upgrade Authora](docs/how-to/upgrade-authora.md)). Existing Clients keep their behaviour: opaque Access Tokens, no PAR, no DPoP, no released Groups and the default appearance.
- **Introspection now checks the audience** (see *Changed*). Access Tokens issued before the upgrade have no audience: only their own Client can introspect them, and the admin API and UserInfo reject them, so for up to their lifetime (one hour by default) APIs may reject requests until applications refresh. The admin interface refreshes on its own.
- **Authora refuses to start if a regular Scope named `groups` exists**, because `groups` is now a System Scope: delete it through the admin API of the previous version first.
- **Identity providers and Back-Channel Logout URIs at private addresses stop working** (see *Security*): set `Authora:ExternalSignIn:AllowPrivateNetworks` or `Authora:BackchannelLogout:AllowPrivateNetworks` for those inside your network, or if Authora reaches the internet through a proxy with a private address.
- Discovery now lists `pushed_authorization_request_endpoint` and `dpop_signing_alg_values_supported`. Libraries that use these when available (e.g. ASP.NET Core 9 and later for PAR) start using them; an API that validates DPoP-bound tokens itself must accept the `DPoP` scheme.
- If an API switches to JWT Access Tokens, keep a replaced signing key in the JWKS for at least its maximum JWT Access Token lifetime, see [Rotate signing keys](docs/how-to/rotate-signing-keys.md). With `Authora:Dpop:RequireNonce`, all instances must share the Data Protection keys.
- The new Permissions `branding.read`, `branding.update`, `users.assign-api-roles` and `groups.assign-api-roles` are created at startup and given to the `admin` Role.
- Users signed in to a Client with *Require MFA* without a second factor are signed out of that Client at its next refresh.

New endpoints, settings, audit events and log events are listed in the [OAuth endpoints](docs/reference/oauth-endpoints.md), [admin API](docs/reference/admin-api.md), [configuration](docs/reference/configuration.md), [audit events](docs/reference/audit-events.md) and [log events](docs/reference/log-events.md) references.

### Added

- Audience-restricted Access Tokens ([RFC 8707](https://www.rfc-editor.org/rfc/rfc8707)): a Confidential Client with a Resource Identifier is an API, and `resource` at `/oauth/authorize` and `/oauth/token` names the APIs a token is meant for, with downscoping and the error `invalid_target`. Authora itself is the resource `{Issuer}/api`. See [Protect an API](docs/how-to/protect-an-api.md#4-give-the-api-a-resource-identifier).
- Optional JWT Access Tokens ([RFC 9068](https://www.rfc-editor.org/rfc/rfc9068)) per API, signed with the ID Token key and with a capped lifetime (default 15 minutes); revocation and introspection keep working. See [Validate JWT Access Tokens](docs/how-to/validate-jwt-access-tokens.md).
- API Roles and released Groups as token claims: APIs define their own Roles, assigned to Users and Groups and released as `roles` only to that API; Groups marked *Released to applications* appear in the claim `groups` for Clients with the new System Scope `groups`. Authora's own Roles and Permissions are never released. See [the access model](docs/explanation/access-model.md#api-roles-and-released-groups-authorization-for-applications).
- Pushed authorization requests ([RFC 9126](https://www.rfc-editor.org/rfc/rfc9126)) at `POST /oauth/par`, optional by default and required per Client or for all Clients.
- Sender-constrained tokens with DPoP ([RFC 9449](https://www.rfc-editor.org/rfc/rfc9449)): proofs bind Access Tokens, the Refresh Tokens of Public Clients and Authorization Codes to the Client's key; optional by default, required per Client. UserInfo and the admin API accept `Authorization: DPoP`. See [Bind tokens with DPoP](docs/how-to/bind-tokens-with-dpop.md).
- **Branding** (Settings › Appearance, `/api/branding`): product name, logo, accent color, greys, corners, light or dark, layout (centered, card or split), background image and footer links for the sign-in, consent and account pages, with a live preview. See [Customize the sign-in pages](docs/how-to/customize-the-sign-in-pages.md).
- Applications can have a logo, homepage, privacy policy and terms of service (RFC 7591 `logo_uri`, `client_uri`, `policy_uri`, `tos_uri`), shown on the sign-in, two-step verification and consent pages, which name the application the User signs in to (can be turned off).
- Users change their name at `/account` and their Email at `/account/email`; the new address must be verified and the old one is notified.
- An analytics overview in the admin interface (sign-ins, failed sign-ins, client tokens and new Users over 7, 14 or 30 days), backed by `GET /api/audit-events/activity`.

### Changed

- Introspection reports an Access Token as active only to its own Client and the Clients in its audience; the admin API and UserInfo accept only tokens with `{Issuer}/api` in their audience.
- New look for the sign-in, consent and account pages, and a calmer admin interface that matches them and follows the Branding. The account pages get a dashboard layout with *Account*, *Security* (formerly *Account and security*) and *Connected apps*; administrators change their own password there.
- The admin interface creates items in dialogs, lists can be searched and filtered, and detail pages link back to their list. It signs in through a pushed authorization request.
- For contributors: the admin interface moved to its own project `src/Authora.AdminUi`; its address and published files are unchanged.
- More details in the audit events `client.updated`, `client.token-issued` and `group.updated` and the log events 6002, 6003 and 6014.

### Security

- `identity-providers.manage` could be turned into other Permissions through the default Groups of a provider. Choosing a default Group is now checked like adding a member.
- `identity-providers.manage` could take over linked Users by changing a provider's Issuer. While accounts are linked, only administrators can change it.
- *Require MFA* on a Client did not stop Grants issued before it from refreshing. They are now revoked at their next refresh.
- Requests to Back-Channel Logout URIs and identity providers could reach Authora's own network, e.g. a cloud metadata service. Non-public addresses are now refused, also after a DNS change, unless allowed by the new settings.

## [0.4.0] - 2026-11-24

### Upgrading

- Stop all instances before applying the three new migrations `BackchannelLogout`, `ExternalIdentityProviders` and `AccountLinking` (see [Upgrade Authora](docs/how-to/upgrade-authora.md)). Sessions started before the upgrade end; Users sign in again.
- **Signing out now revokes tokens** (see *Changed*): applications that kept using their Refresh Token after the User signed out of Authora have to send the User through Authora again. Grants from before the upgrade are not tied to a Session and are not revoked by a sign-out.
- The Data Protection keys now also encrypt the Client Secrets of external identity providers: keep persisting them (`Authora:DataProtection:KeysPath`) and include them in your backups, or every identity provider fails until its Client Secret is set again. See [Persist Data Protection keys](docs/how-to/persist-data-protection-keys.md).
- Instances now send HTTPS requests to the Back-Channel Logout URIs of Clients and to the identity providers you add (discovery, keys, token endpoint): allow that outgoing traffic, and make sure the certificates of the Back-Channel Logout URIs are trusted on the host.

New pages, endpoints, settings, audit events and log events are listed in the [OpenID Connect](docs/reference/openid-connect.md), [admin API](docs/reference/admin-api.md), [configuration](docs/reference/configuration.md), [audit events](docs/reference/audit-events.md) and [log events](docs/reference/log-events.md) references.

### Added

- Back-channel logout ([OpenID Connect Back-Channel Logout 1.0](https://openid.net/specs/openid-connect-backchannel-1_0.html)): Clients with a Back-Channel Logout URI receive a signed Logout Token when a Session in which they got tokens is ended, sent from a database outbox with retries. ID Tokens contain `sid`. See [Receive back-channel logout](docs/how-to/receive-back-channel-logout.md).
- Sign-in through external OpenID Connect identity providers, generic or with a preset for Google, managed in the admin API and interface (new Permissions `identity-providers.read` and `identity-providers.manage`). The provider is a first factor: Users with a second factor still complete it, and Clients see `fed` in `amr`. Signed-in Users link and unlink accounts at `/account/security/external-accounts`. See [Sign in with Google](docs/how-to/sign-in-with-google.md) and [Add an external identity provider](docs/how-to/add-an-external-identity-provider.md).
- Account linking and just-in-time provisioning: an account at a provider with the verified Email of a User is linked only after the person signs in to that User with its existing methods; a matching Email alone never links. Providers can let people sign up (off by default), optionally only from allowed Email domains, and add new Users to default Groups. See [Let people sign up](docs/how-to/add-an-external-identity-provider.md#let-people-sign-up).
- Users without a password, who sign in through a provider and can set a password at `/account/password`; `hasPassword` in the admin API's Users.
- Admin API and interface: see and remove a User's linked accounts.
- The conformance workflow also runs the OpenID Foundation's Back-Channel Logout OP test plan.

### Changed

- Ending a Session on purpose (signing out at `/account/logout` or `/oauth/logout`, password change and reset, removing a second factor, and the admin API's revoke sessions, deactivate, delete, set password, reset MFA and remove passkey) revokes the Grants approved in it, with their Access and Refresh Tokens, for every Client.
- The token endpoint holds a lock on the Session while it creates a Grant from a code, so a sign-out at the same time cannot miss the new Grant.
- The password hash of a deleted User is now removed (`null`) instead of replaced by a placeholder.

## [0.3.0] - 2026-11-23

### Upgrading

- Stop all instances before applying the five new migrations `TwoStepSignIn`, `SessionTokenConcurrency`, `MultiFactorAuthentication`, `MfaRequirements` and `Passkeys` (see [Upgrade Authora](docs/how-to/upgrade-authora.md)). Sessions started before the upgrade end; Users sign in again.
- The Data Protection keys now also encrypt the secrets of authenticator apps: persist them (`Authora:DataProtection:KeysPath`) and include them in your backups, or every authenticator app stops working when they are lost. See [Persist Data Protection keys](docs/how-to/persist-data-protection-keys.md).
- Passkeys are bound to the host of `Authora:OAuth:Issuer`: settle on the final host before Users add them.
- Grants from before the upgrade count as a sign-in with the password only; if you turn on `Authora:Mfa:RequireForAdministrators`, administrators sign in again.

New pages, endpoints, settings, audit events and log events are listed in the [OpenID Connect](docs/reference/openid-connect.md), [admin API](docs/reference/admin-api.md), [configuration](docs/reference/configuration.md), [audit events](docs/reference/audit-events.md) and [log events](docs/reference/log-events.md) references.

### Added

- Two-step sign-in: Users who have set up a second factor complete it at `/account/second-factor` after the password. Wrong second factors count towards the lockout. Users manage their sign-in methods at `/account/security`.
- Multi-factor authentication with an authenticator app (TOTP, RFC 6238) and 10 single-use recovery codes, set up with a QR code at `/account/security/authenticator` (see [Require multi-factor authentication](docs/how-to/require-multi-factor-authentication.md)).
- Passkeys (WebAuthn Level 2) as a phishing-resistant second factor, registered and managed at `/account/security/passkeys`.
- Step-up at `/account/step-up`, for a Session that needs a stronger authentication than it has.
- `amr` (RFC 8176) and `acr` in ID Tokens, with `auth_time` reflecting the latest authentication, and `acr_values` in authorization requests, which steps the Session up when the User can reach the requested level.
- Client setting *Require MFA*: Users step up or set up an authenticator app before the Client gets a code.
- Setting `Authora:Mfa:RequireForAdministrators` (off by default): Users who hold a Permission must use a second factor, and the admin API rejects their Access Tokens from sign-ins with the password only (`insufficient_user_authentication`, RFC 9470).
- Admin API and interface: see a User's authenticator app, recovery codes and passkeys, reset them all or remove a single passkey (new Permission `users.reset-mfa`).
- Signed-in Users whose Email is not verified request a new verification link at `/account/email-verification`.

### Changed

- Deleting a User also deletes their authenticator app, recovery codes and passkeys.
- The pages that use passkeys load the static module `/js/passkeys.js` and allow `script-src 'self'` and `connect-src 'self'`; inline scripts stay forbidden.

## [0.2.0] - 2026-11-21

### Upgrading

- Stop all instances before applying the nine new migrations `OptionalPkce`, `PostLogoutRedirectUris`, `ClientCredentialsGrants`, `BindAuthorizationCodeToSession`, `EmailTokens`, `RememberedConsent`, `BindAuthorizationCodeToConsent`, `BindEmailTokensToSecurityStamp` and `AddUserEmailVerification` (see [Upgrade Authora](docs/how-to/upgrade-authora.md)).
- Authorization Codes issued before the upgrade can no longer be exchanged.
- Existing Users start with an unverified email address.
- `/oauth/introspect` is now rate limited. Resource servers that introspect every request may need a cache or a higher `Authora:RateLimiting:TokenPermitsPerMinute`.
- The production checks at startup now apply in every environment except `Development`, also in `Testing`.

New endpoints, settings, audit events and log events are listed in the [OAuth endpoints](docs/reference/oauth-endpoints.md), [admin API](docs/reference/admin-api.md), [configuration](docs/reference/configuration.md), [audit events](docs/reference/audit-events.md) and [log events](docs/reference/log-events.md) references.

### Added

- RP-initiated logout ([OpenID Connect RP-Initiated Logout 1.0](https://openid.net/specs/openid-connect-rpinitiated-1_0.html)) at `/oauth/logout`, with Post-logout Redirect URIs registered per Client.
- Client Credentials grant for machine-to-machine access, opt-in per Confidential Client.
- Email delivery through SMTP (`Authora:Email`), off until `Authora:Email:Host` is set. Docker Compose includes the mail catcher Mailpit at <http://localhost:8025>.
- Self-service password change at `/account/password`. It revokes the User's other Sessions and all of their Grants.
- Self-service password reset by email at `/account/forgot-password`, without revealing whether an account exists. Administrators can also send reset links. A reset revokes all Sessions and tokens of the User.
- Email verification: `email_verified` now reflects whether the User confirmed their address with the link sent when the User is created or the Email changes. Administrators can send a new link or mark an address as verified.
- Remembered consent for third-party Clients: Users are asked again only for Scopes they have not approved, and see and withdraw their Consents at `/account/consents`. Withdrawing a Consent revokes the Client's tokens for that User.
- PKCE can be made optional for a single Confidential Client, for OpenID Connect libraries that do not send it. It stays required by default, for Public Clients and for first-party Clients.
- Authorization requests sent as a form with `POST /oauth/authorize`.
- Admin interface: verify the audit log's hash chain.
- The OpenID Foundation conformance suite's Basic OP and RP-Initiated Logout OP test plans run on every pull request (see [Run the conformance tests](docs/how-to/run-the-conformance-tests.md)).
- Documentation website at <https://authora.alandutton.de/>.

### Changed

- Redesigned admin interface: grouped sidebar, a start page with recent failures and activity, the audit log drawn as its hash chain, confirmation dialogs for destructive actions, keyboard-reachable table rows, and light and dark appearance. It shows the reason of a `403` from the API.
- Redesigned website homepage.
- An `id_token_hint` must have the header `typ: JWT`, as all ID Tokens Authora issues do.

### Security

- Delegated admin Permissions could be turned into administrator rights, e.g. by assigning `admin` to oneself or setting an administrator's password. Now nobody grants more than they hold, and only administrators act on administrators; violations return `403` and are audited (see [Admin API](docs/reference/admin-api.md#nobody-grants-more-than-they-hold)). `clients.manage-first-party` is now documented as equivalent to `admin`.
- `/oauth/introspect` had no rate limit, so Client Secrets could be guessed there. It now shares the limit of `/oauth/token` and `/oauth/revoke`.
- An Authorization Code issued just before the User signed out could still be exchanged. Codes are now bound to their Session.
- Startup in an environment named `Testing` skipped the production checks, so insecure settings were accepted.

### Fixed

- Website: diagrams failed to render or clipped their labels.

## [0.1.0] - 2026-11-02

First public version.

### Added

- OAuth 2.1 authorization server: Authorization Code grant with mandatory PKCE (`S256`), rotating Refresh Tokens with reuse detection, revocation (RFC 7009), introspection (RFC 7662), `iss` in authorization responses (RFC 9207).
- OpenID Connect provider: discovery, ID Tokens (`RS256`), JWKS, UserInfo, Scopes `openid`, `profile` and `email`, `nonce`, `prompt` and `max_age`.
- Signing keys from PEM files, reloaded without a restart for key rotation.
- Password sign-in with Sessions, lockout and rate limits; consent screen for third-party Clients; first-party Clients.
- Users, Groups, Roles and Permissions for administering Authora; Scopes and Clients with Redirect URIs, allowed and served Scopes, and expiring Secrets.
- Admin API and admin interface with a backend for frontend that keeps tokens out of the browser.
- Audit log with a tamper-evident hash chain and verification endpoint.
- Startup checks that refuse insecure production settings; security headers; health checks; cleanup of expired data.
- Container images for the server and the database migrations, and a Docker Compose setup for local evaluation.
- Documentation following Diátaxis: tutorials, how-to guides, reference and explanation.

[Unreleased]: https://github.com/DuttonAlan/Authora/compare/v0.5.0...HEAD
[0.5.0]: https://github.com/DuttonAlan/Authora/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/DuttonAlan/Authora/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/DuttonAlan/Authora/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/DuttonAlan/Authora/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/DuttonAlan/Authora/releases/tag/v0.1.0
