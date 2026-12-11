# Changelog

All notable changes to Authora are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and Authora uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html). Before 1.0, minor versions may contain breaking changes; they are listed under *Changed* or *Removed*.

## [Unreleased]

### Upgrading

- Apply the new migrations `AddSelfRegistration` and `AddUserSelfRegistered` (see [Upgrade Authora](docs/how-to/upgrade-authora.md)). Registration stays off until an administrator turns it on.
- The new Permissions `registration.read` and `registration.update` are given to the `admin` Role.
- Users can have the new state `PendingApproval`; clients of `GET /api/users` that switch on `state` should expect it.
- Apply the new migrations `AddEmailTemplates` and `AddEmailTemplateConcurrencyToken`. The new Permissions `email-templates.read` and `email-templates.update` are given to the `admin` Role. Emails keep their built-in texts until an administrator changes them.
- Apply the new migration `Localization`. The pages and emails now follow the browser's language: a German browser gets German pages, and Users who chose German get German emails. Set `Authora:Localization:Languages` to `["en"]` to keep everything English. Customized email texts are now per language; the existing ones are the English texts and are also used for other languages until those are customized.

### Added

- Localization of the sign-in, consent, sign-out and account pages and of the emails, in English and German ([#124](https://github.com/DuttonAlan/Authora/issues/124)). The language is taken from `ui_locales` (authorization and end-session requests, also pushed ones), then the language a User chooses on their account page, then `Accept-Language`, then `Authora:Localization:DefaultLanguage`; `Authora:Localization:Languages` sets the offered ones, published as `ui_locales_supported`. The chosen language is released as the `locale` claim with `profile` and returned as `locale` by `GET /api/users/{id}`. Emails are written in the recipient's language (a registration in the language of its page); the email template endpoints take `?language=`, with a fallback to the customized texts of the default language, then to the built-in texts. `<html lang>`, dates and durations follow the language.
- Self-registration: people can create their own account on the sign-in page, confirmed by a link to their email address, optionally waiting for approval by an administrator (`POST /api/users/{id}/approve`). Off by default; needs email delivery. The page does not reveal which addresses have an account. See [Allow self-registration](docs/how-to/allow-self-registration.md).
- Customizable email templates ([#123](https://github.com/DuttonAlan/Authora/issues/123)): administrators change the subject and texts of each of the eleven emails, with placeholders such as `{{user.firstName}}` and `{{validFor}}`, on the new page **Settings › Emails** with a live preview, a test email to themselves and a reset to the built-in texts. Admin API `/api/email-templates`, audit events `email-template.updated` and `email-template.reset`. See [Customize the emails](docs/how-to/customize-the-emails.md).

### Changed

- Audit details of `email-template.updated` and `email-template.reset` start with the language, e.g. `Language en, subject …`.
- Error messages on the account pages no longer end with the name of the invalid parameter, e.g. `(Parameter 'firstName')`.
- `POST /api/users/{id}/activate` and `/deactivate` return `409` for a User who waits for approval; approve them instead, or delete them to reject the registration.
- New Authora logo in the admin interface and on the documentation website.
- Emails show the logo, or the product name, of the Branding at the top, and their button has its accent color.
- The sign-in code is shown on a line of its own in the email, below the text, instead of inside a sentence.

### Security

- .NET packages updated to 10.0.16 for the denial-of-service advisories GHSA-jhxf-6qff-p2jg (`Microsoft.Bcl.Cryptography`) and GHSA-47j5-f64q-w7xc (`Microsoft.Extensions.Identity.Core`). The container images are built on the `10.0` .NET images and pick up the patched runtime when rebuilt.

## [0.6.0] - 2026-12-09

### Upgrading

- **Administrators now need a second factor** (`Authora:Mfa:RequireForAdministrators` is on by default); admin API scripts get `403` until their token comes from a sign-in with two factors. Set it to `false` to keep the old behaviour.
- Apply the six new migrations (see [Upgrade Authora](docs/how-to/upgrade-authora.md)). Existing setups keep their behaviour.
- New Permissions for signing keys, audit export, webhooks and the sign-in policy are given to the `admin` Role.
- Introspection has its own rate limit, `Authora:RateLimiting:IntrospectionPermitsPerMinute`.
- Give containers more than 30 seconds to stop (e.g. `stop_grace_period: 40s`), so queued emails are sent.

### Added

- Automatic generation and rotation of signing keys ([#59](https://github.com/DuttonAlan/Authora/issues/59)). See [Let Authora rotate keys](docs/how-to/rotate-signing-keys.md#let-authora-rotate-keys).
- Audit log export with offline verification, and webhooks for audit events ([#61](https://github.com/DuttonAlan/Authora/issues/61)). See [Stream audit events](docs/how-to/stream-audit-events.md).
- Metrics and traces through OpenTelemetry, off by default ([#60](https://github.com/DuttonAlan/Authora/issues/60)). See [Monitor Authora](docs/how-to/monitor-authora.md).
- Running several instances behind a load balancer ([#62](https://github.com/DuttonAlan/Authora/issues/62)). See [Run several instances](docs/how-to/run-several-instances.md).
- A sign-in policy: password, code by email, passkey alone, or several of them. See [Choose how Users sign in](docs/how-to/configure-sign-in.md).
- Invitations by email, recovery codes for passkey-only Users, and the command `recover-admin` for a locked-out sole administrator.
- A second design, **Box**, a grid background and a reworked Appearance page.

### Changed

- Users without a password can change their email address.
- Rarely used Client settings are grouped under **Advanced** in the admin interface.
- Releases are published only after the tests, the conformance suite and an upgrade test passed.
- The website is updated with each release, so it describes the latest release instead of unreleased changes.

### Security

- Strangers can no longer lock Users out of browsers they signed in with before.
- New passwords must not be among the 10,000 most common ones.
- The rate limits count an IPv6 /64 network as one client.
- Only administrators can give out `clients.manage-first-party`.
- Adding an authenticator app to an account with another second factor needs a step-up.

### Fixed

- Failed or aborted token refreshes no longer use up the Refresh Token.
- Email links stay valid if saving fails because the User changed at the same moment.
- Too many OAuth form parameters and U+0000 in admin API requests no longer return `500`.
- The restore guide restores into an empty database. See [Back up and restore](docs/how-to/back-up-and-restore.md#restore).
- The local `docker-compose.yml` stack starts again with PostgreSQL 18 (remove old volumes with `docker compose down -v`).
- Smaller fixes to the audit log verification, signing key events and the admin interface.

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

[Unreleased]: https://github.com/DuttonAlan/Authora/compare/v0.6.0...HEAD
[0.6.0]: https://github.com/DuttonAlan/Authora/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/DuttonAlan/Authora/compare/v0.4.0...v0.5.0
[0.4.0]: https://github.com/DuttonAlan/Authora/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/DuttonAlan/Authora/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/DuttonAlan/Authora/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/DuttonAlan/Authora/releases/tag/v0.1.0
