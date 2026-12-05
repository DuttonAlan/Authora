# Changelog

All notable changes to Authora are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and Authora uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html). Before 1.0, minor versions may contain breaking changes; they are listed under *Changed* or *Removed*.

## [Unreleased]

### Upgrading

- Apply the new migration `Branding`. It adds the table `identity.branding` for the appearance of the sign-in pages, which stays empty, and the defaults apply, until an administrator changes it. The new Permissions `branding.read` and `branding.update` are created at startup and given to the `admin` Role; give them to other Roles as needed.
- Apply the new migration `BrandingLayoutAndClientPresentation`. It adds the layout, footer links and background image to `identity.branding` (existing settings keep the centered layout), the Client columns `ClientUri`, `PolicyUri` and `TosUri`, and the table `identity.client_logos`.
- Apply the new migration `BrandingVisibility`. It adds `ShowSignInTarget` to `identity.branding`, `true` for existing settings.
- Apply the new migration `AudienceRestrictedAccessTokens` (see [Upgrade Authora](docs/how-to/upgrade-authora.md)). It adds the Client columns `ResourceIdentifier` and `RequiresResourceIndicator`, `Resources` on Authorization Codes and Grants, and `Audience` on Access Tokens.
- **Introspection now checks the audience** (see *Changed*): an API sees a token only if it is in the token's audience, which is fixed when the token is issued. Tokens requested without `resource` are meant for every Client that serves one of their Scopes at that moment, so existing setups keep working, but an API that starts serving a Scope no longer sees tokens issued before.
- Access Tokens issued before the upgrade have no audience: only the Client they were issued to can introspect them, and the admin API and UserInfo reject them. Applications get working tokens on their next refresh, and the admin interface refreshes its token on the first rejected call. Access Tokens live one hour by default, so APIs that introspect tokens of other Clients may reject requests for up to that long.
- Apply the new migration `JwtAccessTokens`. It adds the Client columns `AccessTokenFormat` (`Opaque` for existing Clients) and `MaxAccessTokenLifetime` (900), and `AuthenticatedAt` on Grants. JWT Access Tokens for Grants created before it have no `auth_time`.
- If an API switches to JWT Access Tokens, keep a replaced signing key in the JWKS for at least its maximum JWT Access Token lifetime, see [Rotate signing keys](docs/how-to/rotate-signing-keys.md).
- Apply the new migration `ApiRolesAndReleasedGroups`. It adds the tables `identity.api_roles`, `identity.user_api_roles` and `identity.group_api_roles` and the Group column `IsReleased` (`false` for existing Groups, so no Group is released until you choose to).
- The new System Scope `groups` is created at startup. **Authora refuses to start if a regular Scope named `groups` exists**: delete it through the admin API of the previous version first (Scope Names cannot change, and its Clients lose it). `groups` also appears in `scopes_supported` and `claims_supported` of the discovery document.
- Apply the new migration `PushedAuthorizationRequests`. It adds the table `auth.pushed_authorization_requests` and the Client column `RequiresPushedAuthorizationRequests` (`false` for existing Clients).
- The discovery document now lists `pushed_authorization_request_endpoint`. Libraries that use pushed authorization requests whenever they are available, e.g. ASP.NET Core 9 and later by default, start sending their authorization requests to `/oauth/par` (rate limited like `/oauth/token`).
- Apply the new migration `SenderConstrainedTokensWithDpop`. It adds the table `auth.dpop_proofs`, the Client column `RequiresDpop` (`false` for existing Clients), `JwkThumbprint` on Access and Refresh Tokens and `DpopJkt` on Authorization Codes.
- The discovery document now lists `dpop_signing_alg_values_supported`. Libraries that use DPoP whenever it is available start sending proofs and get DPoP-bound tokens; an API that validates tokens itself must then accept the `DPoP` scheme, see [Bind tokens with DPoP](docs/how-to/bind-tokens-with-dpop.md#accept-dpop-bound-tokens-in-an-api).
- With `Authora:Dpop:RequireNonce`, all instances must share the Data Protection keys (`Authora:DataProtection`), or a nonce issued by one is rejected by another.
- **Identity providers and Back-Channel Logout URIs at private addresses stop working** (see *Security*): set `Authora:ExternalSignIn:AllowPrivateNetworks` for a provider inside your network, e.g. Keycloak at `10.0.0.5`, and `Authora:BackchannelLogout:AllowPrivateNetworks` for Clients inside it. Set them too if Authora reaches the internet through a proxy with a private address.
- Users signed in to a Client with *Require MFA* through a Grant issued before the requirement, without a second factor, are signed out of that Client at its next refresh.

### Added

- Users manage their own profile at `/account`: they change their First and Last Name there, and their Email at `/account/email` after entering their password (a wrong one counts towards the lockout). The new address is unverified until they open the link sent to it, and the old address gets a notice of the change. Audit events `account.profile-updated` and `account.email-changed`, log events 5028 – 5031.
- **Branding** (Settings › Appearance in the admin interface, `/api/branding`): product name, logo (PNG, JPEG or WebP), accent color, greys, corners and light or dark for the sign-in, consent and account pages, with a live preview. Accent colors that white text is not readable on are rejected with a darker suggestion. The pages load the result as `/branding.css`, so the Content Security Policy stays as strict as before. Audit events `branding.updated`, `branding.logo-changed`, `branding.logo-removed`. See [Customize the sign-in pages](docs/how-to/customize-the-sign-in-pages.md).
- The sign-in and two-step verification pages name the application the User signs in to ("Continue to Notes App") with the origin they return to, taken only from the Client and its registered Redirect URIs.
- Layouts for the sign-in, consent and sign-out pages (centered, card or split) with an optional background image, and footer links to a privacy policy, terms of use and help (Settings › Appearance; `layout`, `privacyUrl`, `termsUrl`, `supportUrl` and `/api/branding/background`). Audit events `branding.background-changed` and `branding.background-removed`.
- Applications can have a logo, a homepage, a privacy policy and terms of service (RFC 7591 `logo_uri`, `client_uri`, `policy_uri`, `tos_uri`; the panel *Sign-in page* of a Client, `PUT /api/clients/{id}/presentation` and `/api/clients/{id}/logo`). The sign-in, two-step verification and consent pages show them next to the name. Links must be HTTPS; Authora serves the logos itself.
- Administrators choose whether the sign-in and two-step verification pages name the application (Settings › Appearance › *Application on the sign-in page*; `showSignInTarget` of `/api/branding`, on by default). Every page shows "Powered by Authora" at the bottom, also when the product name replaces "Authora" at the top. The consent screen always names the application. The application now appears as a tile with its logo, or the first letter of its name, above its name and address.
- Audience-restricted Access Tokens ([RFC 8707](https://www.rfc-editor.org/rfc/rfc8707), [#55](https://github.com/DuttonAlan/Authora/issues/55)): a Confidential Client gets an optional Resource Identifier, which makes it an API, and **Require the resource parameter** (admin API `PUT /api/clients/{id}`, **API** panel in the admin interface). `resource` (repeatable) at `/oauth/authorize` and `/oauth/token` for all grant types names the APIs a token is meant for, with downscoping at the token endpoint and on refresh, and the new error `invalid_target`. Authora itself is the resource `{Issuer}/api`. The Scopes of such a token are cut to those its audience serves. See [Protect an API](docs/how-to/protect-an-api.md#4-give-the-api-a-resource-identifier).
- `aud` in introspection responses for Access Tokens.
- Optional JWT Access Tokens ([RFC 9068](https://www.rfc-editor.org/rfc/rfc9068), [#56](https://github.com/DuttonAlan/Authora/issues/56)): an API can choose the **Access Token format** `Jwt` and a **Maximum JWT Access Token lifetime** (default 15 minutes) in the admin API (`accessTokenFormat`, `maxAccessTokenLifetime` at `PUT /api/clients/{id}`) and the **API** panel of the admin interface. A token whose audience is exactly that API is then a JWT (`typ: at+jwt`, `RS256`, signed with the ID Token key from the JWKS) with `iss`, `sub`, `aud`, `client_id`, `iat`, `exp`, `jti`, `scope` and, for Users, `auth_time`, `acr` and `amr`; its lifetime is capped by the API's maximum. Every other token, and every token for the admin API, UserInfo and the admin interface, stays opaque. JWT Access Tokens are stored as hashes like opaque ones, so revocation and introspection keep working. See [Validate JWT Access Tokens](docs/how-to/validate-jwt-access-tokens.md).
- Setting `Authora:OAuth:AllowHttpResourceIdentifiers` for HTTP Resource Identifiers in Development.
- Log event 6020 for `resource` values rejected with `invalid_target`.
- API Roles and released Groups as token claims ([#57](https://github.com/DuttonAlan/Authora/issues/57)). An API defines its own Roles (admin API `GET`, `POST`, `PUT`, `DELETE /api/clients/{id}/api-roles`, Permissions `clients.read` and `clients.update`; **Roles** panel on the API's Client page), which are assigned to Users (`/api/users/{id}/api-roles`, new Permission `users.assign-api-roles`; listed with `users.read`) and Groups (`/api/groups/{id}/api-roles`, new Permission `groups.assign-api-roles`, which adding members to a Group with API Roles needs too), and released as `roles` only in Access Tokens meant for that API: live in introspection responses to the API, at issue time in JWT Access Tokens. Only an administrator can give API Roles to themselves, directly, through a Group they are in or by joining one, and only an administrator can give them to a default Group of an identity provider, which the caller could join by signing up. A Group marked **Released to applications** (`isReleased` at `PUT /api/groups/{id}`) appears in the claim `groups` for Clients granted the new System Scope `groups`: in the ID Token, at UserInfo, at introspection and in JWT Access Tokens. Authora's admin Roles and Permissions are still never released. See [the access model](docs/explanation/access-model.md#api-roles-and-released-groups-authorization-for-applications).
- Audit events `api-role.created`, `api-role.updated`, `api-role.deleted`, `user.api-role-assigned`, `user.api-role-removed`, `group.api-role-assigned` and `group.api-role-removed`, and log events 21001 – 21007.
- `resourceIdentifier` in the list of Clients (`GET /api/clients`), and `isReleased` and `apiRoles` in the Groups of the admin API.
- Pushed authorization requests ([RFC 9126](https://www.rfc-editor.org/rfc/rfc9126), [#92](https://github.com/DuttonAlan/Authora/issues/92)): `POST /oauth/par` takes an authorization request from an authenticated Client, validates it like `/oauth/authorize` and returns a single-use `request_uri` that expires after `Authora:OAuth:PushedAuthorizationRequestLifetime` (60 seconds) unless used; the browser then only sends `client_id` and `request_uri`, and the sign-in, second factor and consent pages return to the reference until the authorization response is sent. Optional by default; required per Client (`requiresPushedAuthorizationRequests` in the admin API and interface) or for all Clients (`Authora:OAuth:RequirePushedAuthorizationRequests`, `require_pushed_authorization_requests` in discovery).
- Log events 6021 – 6023 (stored and rejected pushed requests, rejected references) and 8007 (cleanup of pushed requests).
- Sender-constrained tokens with DPoP ([RFC 9449](https://www.rfc-editor.org/rfc/rfc9449), [#93](https://github.com/DuttonAlan/Authora/issues/93)): a token request with a valid proof in the `DPoP` header gets an Access Token bound to the Client's key (`token_type: DPoP`, `cnf.jkt` in introspection responses and JWT Access Tokens); the Refresh Tokens of Public Clients are bound too and need a proof of the same key. `dpop_jkt` at `/oauth/authorize`, or a proof at `/oauth/par`, binds the Authorization Code. Optional by default, required per Client (`requiresDpop` in the admin API and interface), except for the Client of the admin interface, which sends no proofs (`409`; `isAdminInterface` in `GET /api/clients/{id}`). Proofs are checked for `typ`, an asymmetric `alg` (`ES256`, `ES384`, `RS256`, `PS256`), a public `jwk`, `htm`, `htu`, `iat` and, at resources, `ath`, and each is accepted once, also across instances. Server nonces are supported but off. UserInfo and the admin API accept `Authorization: DPoP` with a proof and reject a bound token sent as `Bearer`. New errors `invalid_dpop_proof` and `use_dpop_nonce`; settings `Authora:Dpop:ProofLifetime` and `Authora:Dpop:RequireNonce`. See [Bind tokens with DPoP](docs/how-to/bind-tokens-with-dpop.md).
- Audit event `oauth.dpop-proof-replayed`, log events 22001 – 22006 (DPoP) and 8008 (cleanup of used proofs).
- `GET /api/audit-events/activity` (Permission `audit.read`): the number of audit events per hour, type and outcome in a period of up to 92 days, for charts. See [Audit events](docs/reference/audit-events.md#activity).
- An analytics overview in the admin interface: sign-ins, failed sign-ins, tokens issued to Clients (`client_credentials`) and new Users over the last 7, 14 or 30 days with the change to the period before and a sparkline each, sign-ins per day (succeeded and failed), and the areas of the audit log with the most events. Each figure links to the matching events in the audit log, and each chart has a table view. It replaces the banner about failed events in the last 24 hours: failed sign-ins are common, and the figures show them in context.

### Changed

- Calmer look for the admin interface, matching the account pages: their cool greys, hairlines and faint card shadows instead of tinted panels, the same corners, small mono labels for the navigation groups and key figures, the current page tinted with the accent in the sidebar, and avatars on the soft accent. It takes the accent color and the greys of the Branding, so it follows the tone chosen under Settings › Appearance. The top bar no longer links to *Change password*; administrators change their own password under *Security* (`/account/security`) like every User.
- The admin interface creates Users, Groups, Roles, Scopes, Clients, identity providers and the Roles of an API in a dialog instead of a form at the top of the page. Every detail page has a link back to its list, which keeps the search and filters it was left with. The lists of Clients, Scopes, Groups, Roles and identity providers can be searched and filtered (e.g. Clients by type, status, and application or API); the filters are kept in the address.
- For contributors: the admin interface moved from `src/Authora.Api/wwwroot/admin` to its own project `src/Authora.AdminUi`. Its address (`/admin/`), headers and the published files (`wwwroot/admin`) are unchanged.
- Simpler look for the sign-in, consent and account pages: one column, thin lines, no decoration, in Authora's indigo and cool greys. The account pages get a dashboard layout: a top bar with the signed-in User, a sidebar with *Account*, *Security*, *Connected apps* and *Sign out* (tabs on narrow screens), and their content in cards. *Account* (`/account`) shows the User with an avatar, their name and Email, and the notice for an unverified Email. *Security* (`/account/security`, formerly *Account and security*) shows the session, two-step verification, signing in (password, linked accounts) and connected applications as rows with their state and actions. *Connected apps* lists each application with its monogram and what it may access.
- Introspection reports an Access Token as active to the Client it was issued to and to the Clients in its audience, no longer to every Client that serves one of its Scopes.
- The admin API and UserInfo accept only Access Tokens with Authora (`{Issuer}/api`) in their audience (`401 invalid_token` otherwise).
- The audit events `client.updated` (Resource Identifier and settings, including the Access Token format and the maximum JWT Access Token lifetime) and `client.token-issued` (audience) and the log events 6002, 6003 and 6014 (audience) contain more details.
- The audit event `group.updated` names whether the Group is released (`IsReleased`).
- The admin interface pushes its authorization request (`/admin/signin`), so it signs in when pushed authorization requests are required. `/admin/signin` shares the rate limit of `/oauth/token`.
- `/oauth/authorize` accepts a `request_uri` issued by `/oauth/par`; any other `request_uri` is still rejected with `request_uri_not_supported`.
- The audit event `client.updated` names whether pushed authorization requests are required.
- The audit event `client.updated` names whether DPoP is required, and `client.token-issued` whether the token is DPoP-bound and to which key thumbprint.
- A request to the admin API or UserInfo without a token is answered with the challenges `Bearer` and `DPoP algs="…"`.
- The CORS policies of the token, pushed authorization request and UserInfo endpoints allow the `DPoP` request header and expose `DPoP-Nonce`.
- Log event 6024 when a Grant is revoked on refresh because its Client requires multi-factor authentication.

### Security

- `identity-providers.manage` could be turned into other Permissions: default Groups of a provider were not checked, so its holder could make a Group with any Role a default Group and sign up through the provider. Choosing a default Group is now checked like adding a member (all Permissions of its Roles; only administrators for Groups with API Roles), with `403` and a failed `identity-provider.created` or `identity-provider.updated` event otherwise.
- `identity-providers.manage` could take over linked Users: a new Issuer kept the links, whose `sub` values are only unique within the old Issuer, so whoever controlled the new one could sign in as those Users. While accounts are linked, only administrators can now change the Issuer (`403` otherwise). Linking an account and changing the Issuer are serialized per provider, and a link is refused if the Issuer changed after the provider reported the account, also for a pending link that waits for the User to sign in.
- *Require MFA* on a Client only rejected Authorization Codes issued without a second factor; Grants issued before kept refreshing for up to `Authora:OAuth:GrantLifetime`. They are now revoked at their next refresh (`invalid_grant`).
- Requests to Back-Channel Logout URIs and to identity providers could reach Authora's own network, e.g. a cloud metadata service. Loopback, private, link-local and other non-public addresses are now refused when connecting, also after a DNS change, unless the new settings `Authora:BackchannelLogout:AllowPrivateNetworks` or `Authora:ExternalSignIn:AllowPrivateNetworks` allow them. An Issuer whose discovery document names another Issuer is no longer quoted in the error.

## [0.4.0] - 2026-11-24

### Upgrading

- Stop all instances before applying the three new migrations `BackchannelLogout`, `ExternalIdentityProviders` and `AccountLinking` (see [Upgrade Authora](docs/how-to/upgrade-authora.md)). Sessions started before the upgrade end; Users sign in again.
- **Signing out now revokes tokens** (see *Changed*): applications that kept using their Refresh Token after the User signed out of Authora have to send the User through Authora again. Grants from before the upgrade are not tied to a Session and are not revoked by a sign-out.
- The Data Protection keys now also encrypt the Client Secrets of external identity providers: keep persisting them (`Authora:DataProtection:KeysPath`) and include them in your backups, or every identity provider fails until its Client Secret is set again. See [Persist Data Protection keys](docs/how-to/persist-data-protection-keys.md).
- Instances now send HTTPS requests to the Back-Channel Logout URIs of Clients and to the identity providers you add (discovery, keys, token endpoint): allow that outgoing traffic, and make sure the certificates of the Back-Channel Logout URIs are trusted on the host.

New pages, endpoints, settings, audit events and log events are listed in the [OpenID Connect](docs/reference/openid-connect.md), [admin API](docs/reference/admin-api.md), [configuration](docs/reference/configuration.md), [audit events](docs/reference/audit-events.md) and [log events](docs/reference/log-events.md) references.

### Added

- Back-channel logout ([OpenID Connect Back-Channel Logout 1.0](https://openid.net/specs/openid-connect-backchannel-1_0.html), [#54](https://github.com/DuttonAlan/Authora/issues/54)): Clients with a Back-Channel Logout URI receive a signed Logout Token when a Session in which they got tokens is ended, sent from a database outbox with retries. ID Tokens contain `sid`. See [Receive back-channel logout](docs/how-to/receive-back-channel-logout.md).
- Sign-in through external OpenID Connect identity providers, generic or with a preset for Google ([#52](https://github.com/DuttonAlan/Authora/issues/52)), managed in the admin API and interface (new Permissions `identity-providers.read` and `identity-providers.manage`). The provider is a first factor: Users with a second factor still complete it, and Clients see `fed` in `amr`. Signed-in Users link and unlink accounts at `/account/security/external-accounts`. See [Sign in with Google](docs/how-to/sign-in-with-google.md) and [Add an external identity provider](docs/how-to/add-an-external-identity-provider.md).
- Account linking and just-in-time provisioning ([#53](https://github.com/DuttonAlan/Authora/issues/53)): an account at a provider with the verified Email of a User is linked only after the person signs in to that User with its existing methods; a matching Email alone never links. Providers can let people sign up (off by default), optionally only from allowed Email domains, and add new Users to default Groups. See [Let people sign up](docs/how-to/add-an-external-identity-provider.md#let-people-sign-up).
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
- Passkeys (WebAuthn Level 2) as a phishing-resistant second factor, registered and managed at `/account/security/passkeys` ([#50](https://github.com/DuttonAlan/Authora/issues/50)).
- Step-up at `/account/step-up`, for a Session that needs a stronger authentication than it has.
- `amr` (RFC 8176) and `acr` in ID Tokens, with `auth_time` reflecting the latest authentication, and `acr_values` in authorization requests, which steps the Session up when the User can reach the requested level.
- Client setting *Require MFA*: Users step up or set up an authenticator app before the Client gets a code.
- Setting `Authora:Mfa:RequireForAdministrators` (off by default): Users who hold a Permission must use a second factor, and the admin API rejects their Access Tokens from sign-ins with the password only (`insufficient_user_authentication`, RFC 9470).
- Admin API and interface: see a User's authenticator app, recovery codes and passkeys, reset them all or remove a single passkey (new Permission `users.reset-mfa`).
- Signed-in Users whose Email is not verified request a new verification link at `/account/email-verification` ([#77](https://github.com/DuttonAlan/Authora/issues/77)).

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

[Unreleased]: https://github.com/DuttonAlan/Authora/compare/v0.4.0...HEAD
[0.4.0]: https://github.com/DuttonAlan/Authora/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/DuttonAlan/Authora/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/DuttonAlan/Authora/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/DuttonAlan/Authora/releases/tag/v0.1.0
