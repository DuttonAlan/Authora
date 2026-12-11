# Admin API

The admin API under `/api/*` manages Authora. The admin interface uses it, and scripts can too; see [Call the admin API](../how-to/call-the-admin-api.md).

- **Authentication:** an Access Token of Authora with the Scope `authora.admin` and `{Issuer}/api` in its audience (any token requested without `resource`, or with `resource={Issuer}/api`; otherwise `401 invalid_token`, see [Resources](oauth-endpoints.md#resources)), as `Authorization: Bearer …`, or for a DPoP-bound token as `Authorization: DPoP …` with a proof in the `DPoP` header that has `ath` and the method and URL of the request ([RFC 9449](https://www.rfc-editor.org/rfc/rfc9449); a bound token sent as `Bearer`, or an invalid proof, gets `401` with `WWW-Authenticate: Bearer error="invalid_token"` or `DPoP error="invalid_dpop_proof"`, see [DPoP](oauth-endpoints.md#dpop)). ID Tokens and Session cookies are not accepted. With `Authora:Mfa:RequireForAdministrators`, the token of a User who holds a Permission must come from a sign-in with two factors, whichever Client it was issued to; otherwise `403` with `WWW-Authenticate: Bearer error="insufficient_user_authentication", acr_values="urn:authora:acr:mfa"` ([RFC 9470](https://www.rfc-editor.org/rfc/rfc9470)), and the Client sends the User to `/oauth/authorize` again. The admin interface's own cookie is accepted only together with the header `X-Authora-Admin: 1` from the same origin.
- **Authorization:** every action needs the Permission in the tables below. Permissions come from the User's Roles, directly or through Groups, and are loaded on every request. Actions that give out rights or act on a User are also checked against the caller's own rights, see [Nobody grants more than they hold](#nobody-grants-more-than-they-hold).
- **Format:** JSON in and out; enums as strings. Errors are [problem details](https://www.rfc-editor.org/rfc/rfc9457): `400` (validation), `401`, `403` (missing Permission without a body, or a change that would exceed the caller's rights with a `detail`), `404`, `409` (conflict with the current state).
- **Lists:** `GET /api/users` and `GET /api/audit-events` are paged: they take `page` (from 1) and `pageSize` and return `{"items": […], "total": n}`. The other lists return a plain JSON array.
- **No CORS:** the admin API cannot be called from other origins in a browser.
- **Schema:** the OpenAPI document and Swagger UI (`/swagger`) are served in `Development`.

## Current User

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/me` | – | The signed-in User and their Permissions, and `emailEnabled`: whether email delivery is configured, and `passwordEnabled`: whether Users sign in with a password. |

## Users

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/users` | `users.read` | List; filter by `state` (`Active`, `Inactive`, `PendingApproval`, `Deactivated`, `Deleted`) and `search` (part of the Email, first or last name). `pageSize` 1 to 100, default 25. Each item has `hasPassword` and `invitationPending`. |
| `GET /api/users/{id}` | `users.read` | Details, including `emailVerified` and `emailVerifiedAt` (`null` while the Email is not verified), and `hasPassword` (`false` for a User who signed up through an identity provider and has not set a password), and `invitationPending` (`true` until an invited User has chosen a password), and `locale`, the language the User chose for the pages and emails (`null` for none). `hasSignInMethod` is `false` if the User has no way to sign in under the [sign-in policy](#sign-in-policy); send them a setup link with `POST /api/users/{id}/invitation`. |
| `POST /api/users` | `users.create` | Create, with `email`, `firstName`, `lastName` and optionally an initial `password` (12 to 128 characters, not a common one). Without `password`, the User is [invited by email](oauth-endpoints.md#invitations) to choose it (`400` if email delivery is not configured). The response has the `id` and `invitationSent`: `true`, `false` if the User was created but the mail server did not accept the email, or `null` with a password. With a password, a verification link is sent in the background (see [Email verification](oauth-endpoints.md#email-verification)). |
| `POST /api/users/{id}/invitation` | `users.create` | Send the invitation again; earlier ones stop working. `204` once the mail server accepted the email; `409` if email delivery is not configured, the User is deactivated or deleted, or already has a password or signed in; `502` if the mail server could not be reached or rejected the email. Also sends a setup link to a User who has no way to sign in anymore, e.g. after their passkey was removed. |
| `PUT /api/users/{id}` | `users.update` | Change Email or name. A different Email is no longer verified and gets a new verification link, or a new invitation if the User is still invited (then `200` with `invitationSent` instead of `204`; after `false`, send it again with `POST /api/users/{id}/invitation`); a change of upper and lower case keeps the verification. |
| `POST /api/users/{id}/email-verification` | `users.update` | Email the User a link to confirm their address (see [Email verification](configuration.md#email-verification)); earlier links stop working. `204` once the mail server accepted the email; `409` if email delivery is not configured, the User is deactivated or deleted, or the Email is already verified; `502` if the mail server could not be reached or rejected the email. |
| `POST /api/users/{id}/email-verified` | `users.update` | Mark the Email as verified without a link, so `email_verified` becomes `true`. Applications may trust a verified Email to belong to the User, so only mark addresses the User is known to own. Open verification links stop working. Idempotent; `409` if the User is deleted. |
| `DELETE /api/users/{id}` | `users.delete` | Delete; ends all Sessions and tokens. |
| `POST /api/users/{id}/deactivate` | `users.manage-access` | Block sign-in and end all Sessions and tokens. `409` for a User who waits for approval: approve them, or delete them to reject the registration. |
| `POST /api/users/{id}/activate` | `users.manage-access` | Allow sign-in again. `409` for a User who waits for approval: approve them instead. |
| `POST /api/users/{id}/approve` | `users.manage-access` | Approve a [self-registered](#registration) User in the state `PendingApproval`, so they can sign in. They get an email that says so, if email delivery is configured. `409` if the User does not wait for approval. To reject a registration, delete the User. |
| `POST /api/users/{id}/unlock` | `users.manage-access` | End a lockout after failed sign-ins, also in browsers that count on their own. `lockoutEndAt` of the User is the latest of these lockouts. |
| `POST /api/users/{id}/revoke-sessions` | `users.manage-access` | Sign out everywhere: end all Sessions and tokens. |
| `PUT /api/users/{id}/password` | `users.set-password` | Set a new password; ends all Sessions and tokens. |
| `POST /api/users/{id}/password-reset` | `users.set-password` | Email the User a link to choose a new password themselves (see [Password reset](configuration.md#password-reset)). The current password keeps working until the link is used, and earlier links stop working. `204` once the mail server accepted the email; `409` if email delivery is not configured or the User is deactivated or deleted; `502` if the mail server could not be reached or rejected the email (the server log has the reason). |
| `GET /api/users/{id}/roles` | `users.read` | Directly assigned Roles and Roles from Groups. |
| `PUT /api/users/{id}/roles/{roleId}` | `users.assign-roles` | Assign a Role. |
| `DELETE /api/users/{id}/roles/{roleId}` | `users.assign-roles` | Remove a Role. |
| `GET /api/users/{id}/api-roles` | `users.read` | [API Roles](#api-roles) assigned directly and through Groups, with their API (`clientId`, `clientName`), `isDirect` and `groups`. |
| `PUT /api/users/{id}/api-roles/{apiRoleId}` | `users.assign-api-roles` | Assign an API Role. Only an administrator can assign one to themselves (`403`). |
| `DELETE /api/users/{id}/api-roles/{apiRoleId}` | `users.assign-api-roles` | Remove a directly assigned API Role; one from a Group stays. |
| `GET /api/users/{id}/permissions` | `users.read` | Effective Permissions and their source. |
| `GET /api/users/{id}/groups` | `users.read` | Groups the User is a member of. |
| `GET /api/users/{id}/consents` | `users.read` | Consents: the third-party Clients the User approved, with `clientId`, `clientName`, the approved `scopes` (`id`, `name`, `displayName`), `createdAt` and `modifiedAt` (Scopes last added). |
| `DELETE /api/users/{id}/consents/{clientId}` | `users.manage-access` | Revoke the Consent for a Client and the User's Grants for it, so its tokens for the User stop working and the User is asked again. Idempotent. |
| `GET /api/users/{id}/mfa` | `users.read` | Multi-factor authentication: `enabled` (the User completes a second factor after the password: they have an authenticator app or a passkey), `authenticatorApp` (`enrolledAt`, `lastUsedAt`; `null` without an app, an unfinished setup does not count), `recoveryCodes` (`remaining`, `total`, `createdAt`, `lastUsedAt`; `null` without codes) and `passkeys`, oldest first (`id`, `name`, `createdAt`, `lastUsedAt`, `isSynced` (may be synced to other devices, records `swk` instead of `hwk`), `aaGuid` (the authenticator model, all zeros if unknown), `transports`; empty without passkeys). Never the secret, the codes, or the credential Ids and public keys of passkeys. |
| `DELETE /api/users/{id}/mfa` | `users.reset-mfa` | Reset multi-factor authentication, e.g. after the User lost their phone and their recovery codes: removes the authenticator app, the recovery codes and all passkeys, and ends all Sessions and tokens. The User then signs in without a second step until they set up a new one; if a passkey was their only way to sign in, send a setup link. Idempotent; `409` if the User is deleted. See [Require multi-factor authentication](../how-to/require-multi-factor-authentication.md). |
| `DELETE /api/users/{id}/passkeys/{passkeyId}` | `users.reset-mfa` | Remove one passkey, e.g. on a lost security key; the other passkeys and the authenticator app stay. Ends all Sessions and tokens. `404` if the User has no such passkey, `409` if the User is deleted. |
| `GET /api/users/{id}/external-identities` | `users.read` | Accounts at identity providers linked to the User, in the order they were linked: `id`, `providerId`, `providerName`, `providerSlug`, `isProviderEnabled`, `email` (as the provider reported it when the account was linked; only for display), `createdAt`, `lastUsedAt`. Never the `sub` at the provider. |
| `DELETE /api/users/{id}/external-identities/{identityId}` | `users.manage-access` | Remove a linked account: the User can no longer sign in through it. Existing Sessions stay; end them with `revoke-sessions` if needed. `404` if the User has no such link; `409` if the User is deleted, or has no other way to sign in under the sign-in policy (set a password or send a reset link first). |

Every endpoint above that ends Sessions revokes them explicitly, with the Grants approved in them, and notifies their Clients that have a Back-Channel Logout URI (see [Back-channel logout](openid-connect.md#back-channel-logout)).

## Groups

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/groups` | `groups.read` | List. |
| `GET /api/groups/{id}` | `groups.read` | Details, with Roles, `isReleased` and API Roles (`apiRoles`). |
| `POST /api/groups` | `groups.create` | Create, with `name` (`a-z`, `0-9`, `.`, `_`, `-`), `displayName`, `description`. |
| `PUT /api/groups/{id}` | `groups.update` | Change `name`, `displayName`, `description` or `isReleased` (release the Group's Name in the [`groups` claim](openid-connect.md#groups)). |
| `DELETE /api/groups/{id}` | `groups.delete` | Delete. |
| `PUT /api/groups/{id}/roles/{roleId}` | `groups.assign-roles` | Assign a Role (not `admin`). |
| `DELETE /api/groups/{id}/roles/{roleId}` | `groups.assign-roles` | Remove a Role. |
| `PUT /api/groups/{id}/api-roles/{apiRoleId}` | `groups.assign-api-roles` | Assign an [API Role](#api-roles) to every member. Only an administrator can assign one to a Group they are a member of, or to a default Group of an identity provider, which they could join by signing up (`403`). |
| `DELETE /api/groups/{id}/api-roles/{apiRoleId}` | `groups.assign-api-roles` | Remove an API Role. |
| `GET /api/groups/{id}/members` | `groups.read` | Members. |
| `PUT /api/groups/{id}/members/{userId}` | `groups.manage-members` | Add a member. To a Group with API Roles also `groups.assign-api-roles`, and only an administrator can add themselves (`403`). |
| `DELETE /api/groups/{id}/members/{userId}` | `groups.manage-members` | Remove a member. |

## Roles and Permissions

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/roles` | `roles.read` | List. |
| `GET /api/roles/{id}` | `roles.read` | Details with Permissions. |
| `POST /api/roles` | `roles.create` | Create, with `name` (`a-z`, `0-9`, `.`, `_`, `-`), `displayName`, `description`. |
| `PUT /api/roles/{id}` | `roles.update` | Change. |
| `DELETE /api/roles/{id}` | `roles.delete` | Delete (not System Roles). |
| `PUT /api/roles/{id}/permissions/{permissionId}` | `roles.grant-permissions` | Grant a Permission (not on `admin`). |
| `DELETE /api/roles/{id}/permissions/{permissionId}` | `roles.grant-permissions` | Revoke a Permission (not on `admin`). |
| `GET /api/permissions` | `permissions.read` | All Permissions. |

## Scopes

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/scopes` | `scopes.read` | List. |
| `GET /api/scopes/{id}` | `scopes.read` | Details. |
| `POST /api/scopes` | `scopes.create` | Create, with `name`, `displayName` (shown on the consent screen), `description`. |
| `PUT /api/scopes/{id}` | `scopes.update` | Change the display name or description. |
| `DELETE /api/scopes/{id}` | `scopes.delete` | Delete. `409` while Clients use it, unless `?force=true`, which removes it from them. System Scopes cannot be deleted. |

## Clients

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/clients` | `clients.read` | List, with `resourceIdentifier` for APIs. |
| `GET /api/clients/{id}` | `clients.read` | Details, including Redirect URIs, Post-logout Redirect URIs, Scopes, Secrets (without values), `isFirstParty`, `isPkceOptional`, `requiresMfa`, `requiresPushedAuthorizationRequests`, `requiresDpop`, `isAdminInterface` (the Client of the admin interface), `backchannelLogoutUri`, `backchannelLogoutSessionRequired`, `resourceIdentifier`, `requiresResourceIndicator`, `accessTokenFormat`, `maxAccessTokenLifetime`, and how Users see the application: `clientUri`, `policyUri`, `tosUri` and `logoUrl` (`null` without a logo). |
| `POST /api/clients` | `clients.create` | Register, with `name`, `type` (`Public` or `Confidential`), and optionally `grantTypes` (`authorization_code`, `refresh_token`, `client_credentials`; default the first two, see below), `accessTokenTTL`, `refreshTokenTTL` (seconds), `redirectUris`, `postLogoutRedirectUris`, `scopeIds`. For a Confidential Client, the response contains its first Secret, once. |
| `PUT /api/clients/{id}` | `clients.update` | Change name, Grant Types, token lifetimes, the back-channel logout, the API settings or whether pushed authorization requests or DPoP are required; omitted or `null` members stay unchanged. `client_credentials` cannot be newly allowed while first-party (`409`); keeping or removing it can. `backchannelLogoutUri`: absolute, without fragment or user information, HTTPS (`400` otherwise), or `""` to remove it; see [Back-channel logout](openid-connect.md#back-channel-logout). `backchannelLogoutSessionRequired` only records whether the Client needs `sid`, which Authora always sends. `resourceIdentifier` makes a Confidential Client an API ([RFC 8707](https://www.rfc-editor.org/rfc/rfc8707)), named by other Clients with `resource`: absolute, HTTPS (HTTP only with `Authora:OAuth:AllowHttpResourceIdentifiers`), without query, fragment or user information, not `{Issuer}/api` (`400` otherwise, also for a Public Client), unique (`409`), or `""` to remove it, which also resets `requiresResourceIndicator`, `accessTokenFormat` and `maxAccessTokenLifetime`. Like serving a Scope, it decides which tokens the Client sees at introspection. `requiresResourceIndicator`: tokens are meant for the API only if `resource` named it; needs a Resource Identifier (`400`). See [Resources](oauth-endpoints.md#resources). `accessTokenFormat`: `Opaque` (default) or `Jwt` ([RFC 9068](https://www.rfc-editor.org/rfc/rfc9068)) for tokens meant for exactly this API; `Jwt` needs a Resource Identifier (`400`). `maxAccessTokenLifetime`: seconds, 1 to 86400, default 900; caps the lifetime of JWT Access Tokens for the API; needs a Resource Identifier (`400`). See [JWT Access Tokens](oauth-endpoints.md#jwt-access-tokens). `requiresPushedAuthorizationRequests`: the Client must push its authorization requests to `POST /oauth/par` ([RFC 9126](https://www.rfc-editor.org/rfc/rfc9126)); `/oauth/authorize` without `request_uri` is rejected with `invalid_request`. See [Pushed authorization requests](oauth-endpoints.md#pushed-authorization-requests). `requiresDpop`: every token request of the Client must carry a DPoP proof ([RFC 9449](https://www.rfc-editor.org/rfc/rfc9449)), so all its Access Tokens are bound to its key; a request without one is rejected with `invalid_dpop_proof`. It cannot be set for the admin interface's Client, which sends no proofs (`409`); it only protects the tokens at APIs that check the proofs. See [DPoP](oauth-endpoints.md#dpop). |
| `DELETE /api/clients/{id}` | `clients.delete` | Delete, with all its codes, Grants and API Roles. |
| `POST /api/clients/{id}/enable` | `clients.update` | Enable. |
| `POST /api/clients/{id}/disable` | `clients.update` | Disable; revokes all its Grants. |
| `PUT /api/clients/{id}/first-party` | `clients.manage-first-party` | Mark as first-party: no consent screen. **Equivalent to administrator**, see [Permissions](#permissions). |
| `DELETE /api/clients/{id}/first-party` | `clients.manage-first-party` | Mark as third-party again. |
| `PUT /api/clients/{id}/pkce-optional` | `clients.update` | Let a Confidential Client send authorization requests without PKCE; `400` for a Public Client, `409` while first-party. See [PKCE](oauth-endpoints.md#pkce). |
| `PUT /api/clients/{id}/presentation` | `clients.update` | Set the homepage, privacy policy and terms of service the sign-in and consent pages show next to the name, body `{"clientUri", "policyUri", "tosUri"}` (RFC 7591 names). All three are replaced; `null` or `""` removes one. Each must be an absolute HTTPS link (`400` otherwise, e.g. for `javascript:` or `http:`). |
| `PUT /api/clients/{id}/logo` | `clients.update` | Set the logo shown next to the name, body `{"image": "<Base64>"}`: PNG, JPEG or WebP, at most 256 KiB, recognized from the content; `400` for SVG. Served publicly at `/clients/{id}/logo`. |
| `DELETE /api/clients/{id}/logo` | `clients.update` | Remove the logo. Succeeds also without one. Deleting the Client deletes its logo. |
| `DELETE /api/clients/{id}/pkce-optional` | `clients.update` | Require PKCE again. |
| `PUT /api/clients/{id}/mfa-required` | `clients.update` | Require multi-factor authentication: Users step up or set up an authenticator app before the Client gets a code; `interaction_required` with `prompt=none`. Codes issued before without it can no longer be exchanged, and Grants issued before without it are revoked at their next refresh (`invalid_grant`), so the User signs in again with a second factor. See [Step-up and required MFA](openid-connect.md#step-up-and-required-mfa). |
| `DELETE /api/clients/{id}/mfa-required` | `clients.update` | No longer require multi-factor authentication. |
| `POST /api/clients/{id}/redirect-uris` | `clients.update` | Add a Redirect URI (not while first-party, and not the admin interface's `{Issuer}/admin/callback` for a Client that requires DPoP: `409`). |
| `DELETE /api/clients/{id}/redirect-uris` | `clients.update` | Remove a Redirect URI. |
| `POST /api/clients/{id}/post-logout-redirect-uris` | `clients.update` | Add a Post-logout Redirect URI, body `{"uri": "…"}`; same rules as Redirect URIs, also not while first-party. See [Logout](openid-connect.md#logout). |
| `DELETE /api/clients/{id}/post-logout-redirect-uris?uri=…` | `clients.update` | Remove a Post-logout Redirect URI. |
| `PUT /api/clients/{id}/scopes/{scopeId}` | `clients.update` | Allow a Scope (not while first-party). |
| `DELETE /api/clients/{id}/scopes/{scopeId}` | `clients.update` | Disallow a Scope. |
| `PUT /api/clients/{id}/served-scopes/{scopeId}` | `clients.update` | Let this Confidential Client introspect tokens with the Scope that are meant for it. Only tokens issued afterwards are meant for it. |
| `DELETE /api/clients/{id}/served-scopes/{scopeId}` | `clients.update` | Stop serving the Scope. |
| `GET /api/clients/{id}/api-roles` | `clients.read` | The [API Roles](#api-roles) of the Client, ordered by Name. |
| `POST /api/clients/{id}/api-roles` | `clients.update` | Create an API Role, with `name` (unique per API, printable ASCII without spaces, `"` and `\`, like a Scope Name; cannot be changed), `displayName`, `description`. `409` if the Client has no Resource Identifier or the Name is taken. Returns `201` with the API Role. |
| `PUT /api/clients/{id}/api-roles/{apiRoleId}` | `clients.update` | Change `displayName` or `description`. |
| `DELETE /api/clients/{id}/api-roles/{apiRoleId}` | `clients.update` | Delete an API Role and its assignments. |
| `POST /api/clients/{id}/secrets` | `clients.manage-secrets` | Create a Secret, optionally with `expiresAt` (default 1 year, at most 2 years). The value is returned once. |
| `POST /api/clients/{id}/secrets/{secretId}/revoke` | `clients.manage-secrets` | Revoke a Secret. |

Grant Types: `refresh_token` requires `authorization_code`. `client_credentials` lets the Client obtain Access Tokens for itself, without a User (see [`grant_type=client_credentials`](oauth-endpoints.md#grant-type-client-credentials)); it is never allowed by default, and only for Confidential Clients (`400` otherwise).

### API Roles

An API (a Client with a Resource Identifier) defines its own Roles for its authorization, e.g. `manager` and `viewer`. They are assigned to Users and Groups, and a User's effective API Roles are the direct ones plus those of their Groups. They are released as `roles` only in Access Tokens whose audience is that API: live at [introspection](oauth-endpoints.md#introspection), when issued in [JWT Access Tokens](oauth-endpoints.md#jwt-access-tokens). They are never in ID Tokens or UserInfo, never in tokens without a User, and a deactivated or deleted User has none. API Roles are unrelated to Authora's own Roles and hold no Permissions. Deleting the API deletes its API Roles.

## Identity providers

External OpenID Connect providers through which Users with a linked account sign in, see [Add an external identity provider](../how-to/add-an-external-identity-provider.md). Client Secrets are stored encrypted and never returned; responses only say whether one is set (`hasClientSecret`).

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/identity-providers` | `identity-providers.read` | List, in the order of the sign-in page (`sortOrder`, then `name`). |
| `GET /api/identity-providers/{id}` | `identity-providers.read` | Details: `name`, `slug`, `preset`, `issuer`, `clientId`, `hasClientSecret`, `scopes`, `isEnabled`, `sortOrder`, `redirectUri` (to register at the provider), `allowSignUp`, `allowedEmailDomains`, `defaultGroups` (`id`, `name`, `displayName`), `linkedIdentities`. |
| `POST /api/identity-providers` | `identity-providers.manage` | Create, with `name`, `slug` (lowercase letters, digits and hyphens, at most 50; cannot be changed, because it is part of the Redirect URI `{Issuer}/account/external/{slug}/callback`), `preset` (`Generic` or `Google`), `issuer` (required for `Generic`; `Google` always uses `https://accounts.google.com`), `clientId`, and optionally `clientSecret`, `scopes` (default `openid email profile`; `openid` is always added), `sortOrder` (default 0), `isEnabled` (default `true`), and the sign-up settings `allowSignUp` (default `false`), `allowedEmailDomains` (default none) and `defaultGroupIds` (default none), see below. The discovery document of the Issuer is fetched once: `400` if it cannot be fetched, names another `issuer`, lacks an endpoint or key set, or the Issuer, its authorization endpoint, token endpoint or key set is not HTTPS. `409` for a used Slug. Every User who signs up joins the default Groups, so they are checked like adding a member: `403` if the caller does not hold all Permissions of a Group's Roles, or a Group has API Roles (the caller could sign up themselves); administrators are exempt. The response contains the `id` and the `redirectUri`. |
| `PUT /api/identity-providers/{id}` | `identity-providers.manage` | Change `name`, `issuer` (not for `Google`), `clientId`, `scopes`, `sortOrder`, `allowSignUp`, `allowedEmailDomains`, `defaultGroupIds`; omitted or `null` members stay unchanged. A new Issuer is checked like on creation; while accounts are linked through the provider, only an administrator may change it (`403`), because the links keep the `sub` values of the old Issuer and whoever controls the new one could sign in as those Users. The lists replace the current ones. New default Groups are checked like on creation (`403`); Groups that already are default Groups are not checked again. |
| `DELETE /api/identity-providers/{id}` | `identity-providers.manage` | Delete. `409` while accounts are linked through it: disable it instead, or have the Users unlink first. |
| `POST /api/identity-providers/{id}/enable` | `identity-providers.manage` | Enable: shown on the sign-in page. |
| `POST /api/identity-providers/{id}/disable` | `identity-providers.manage` | Disable: hidden, and sign-ins through it are rejected, also those already running. Linked accounts are kept. |
| `PUT /api/identity-providers/{id}/secret` | `identity-providers.manage` | Set the Client Secret, body `{"clientSecret": "…"}` (at most 500 characters). |
| `DELETE /api/identity-providers/{id}/secret` | `identity-providers.manage` | Remove the Client Secret: Authora then authenticates at the provider with its Client Id and PKCE only. |

## Branding

The appearance of the sign-in, consent and account pages: one for the whole server, see [Customize the sign-in pages](../how-to/customize-the-sign-in-pages.md). Until it is changed, the defaults apply (`Authora`, `#3451b2`, `Cool`, `Rounded`, `System`, `Centered`, application shown, no links or images). `productName` replaces "Authora" at the top of the pages; "Powered by Authora" is always shown at the bottom.

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/branding` | `branding.read` | `productName`, `accentColor` (`#rrggbb`), `neutralTone` (`Warm`, `Neutral` or `Cool`), `cornerStyle` (`Sharp`, `Rounded` or `Round`), `colorScheme` (`System`, `Light` or `Dark`), `layout` (`Centered`, `Card` or `Split`), `design` (`Default` or `Box`), `backgroundPattern` (`None` or `Grid`), `showSignInTarget`, the footer links `privacyUrl`, `termsUrl` and `supportUrl`, `logoContentType` and `logoUrl`, `backgroundContentType` and `backgroundUrl` (`null` when not set), `modifiedAt`. |
| `PUT /api/branding` | `branding.update` | Change all values at once: `productName` (at most 60 characters), `accentColor`, `neutralTone`, `cornerStyle` and `colorScheme` are required; `layout` defaults to `Centered`; `design` (the design of the admin interface and of the sign-in, consent and account pages) defaults to `Default`; `backgroundPattern` (behind the content of the admin interface and the pages) defaults to `None`; `showSignInTarget` (name the application on the sign-in and two-step verification pages; the consent screen always does) defaults to `true`; a missing or `null` footer link is removed. The footer links must be absolute HTTPS links, `supportUrl` may also be a `mailto:` address (`400` otherwise). White text on `accentColor` must reach a contrast of 4.5:1, otherwise `400` with a darker shade that works. This instance shows the change at once, other instances within 30 seconds. |
| `PUT /api/branding/logo` | `branding.update` | Set the logo, body `{"image": "<Base64>"}`: PNG, JPEG or WebP, at most 256 KiB, recognized from the content. `400` for SVG or any other type. |
| `DELETE /api/branding/logo` | `branding.update` | Remove the logo. Succeeds also without one. |
| `PUT /api/branding/background` | `branding.update` | Set the background image of the `Card` and `Split` layouts, body `{"image": "<Base64>"}`: PNG, JPEG or WebP, at most 1 MiB; `400` for SVG. |
| `DELETE /api/branding/background` | `branding.update` | Remove the background image; `Split` then shows the accent color. Succeeds also without one. |

## Sign-in policy

How every User signs in, see [Choose how Users sign in](../how-to/configure-sign-in.md).

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/sign-in-policy` | `sign-in-policy.read` | `passwordEnabled` (default `true`), `emailCodeEnabled`, `passkeyEnabled`, `requireMfa`, `emailCodeAfterPassword` (default `false`), `emailEnabled` (whether email delivery is configured) and `modifiedAt`. |
| `PUT /api/sign-in-policy` | `sign-in-policy.update` | Replace the five settings, all required. `400` if they cannot work: no way to sign in is left, codes without email delivery, `emailCodeAfterPassword` without passwords, or passwords off without email delivery and without an enabled identity provider. `409` if the caller could not sign in anymore. |
| `POST /api/sign-in-policy/preview` | `sign-in-policy.read` | Same body, saves nothing. Returns `usersWithoutSignIn`: how many active Users could not sign in. Pending invitations do not count. |

While password, email code and passkey are all off, the last enabled identity provider cannot be disabled or deleted (`409`).

## Registration

Whether people can create their own account on the sign-in page, see [Allow self-registration](../how-to/allow-self-registration.md).

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/registration-policy` | `registration.read` | `enabled` and `requireApproval` (both default `false`), `emailEnabled` (whether email delivery is configured; without it, registration is not offered even when enabled) and `modifiedAt`. |
| `PUT /api/registration-policy` | `registration.update` | Replace both settings, both required. `400` if `enabled` is `true` while email delivery is not configured. |

Self-registered Users who wait for approval have the state `PendingApproval`; list them with `GET /api/users?state=PendingApproval`, approve them with `POST /api/users/{id}/approve`, or delete them to reject the registration.

## Email templates

The texts of the emails Authora sends, see [Customize the emails](../how-to/customize-the-emails.md). `{type}` is one of `password-reset`, `invitation`, `invitation-without-password`, `email-verification`, `password-changed`, `password-was-reset`, `email-changed`, `sign-in-code`, `registration`, `already-registered` and `account-approved`; another is `404`. The texts are stored per language: every endpoint takes the query parameter `language`, one of the offered languages (`Authora:Localization:Languages`, see [Configuration](configuration.md#languages)), e.g. `?language=de`; without it, the default language. Another language is `400`.

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/email-templates` | `email-templates.read` | Every email: `type`, `name`, `description`, `customized` (an administrator changed one of its texts in the language) and `modifiedAt`, and `customizedLanguages`, the languages whose texts were changed, e.g. `["en", "de"]`. |
| `GET /api/email-templates/{type}` | `email-templates.read` | `texts` (`subject`, `intro`, `buttonText`, `outro`: the texts that apply), `defaults` (the built-in texts of the language), `customized`, `language`, `languages` (the offered ones), `defaultLanguage`, `action` (what Authora inserts between `intro` and `outro`: `Link`, a button and the plain link; `Code`; or `None`), `placeholders` (`name`, `description`, `optional`, `example`), `preview` (`productName`, `accentColor`, `logoUrl`, and the sample `link` or `code`) and `modifiedAt`. `buttonText` is `null` for an email without a link. |
| `PUT /api/email-templates/{type}` | `email-templates.update` | Replace the four texts; one that is `null` or empty keeps the built-in text. Returns the email like `GET`. `400` for an unknown placeholder, a text that is too long (subject 200, button 60, intro and outro 2000 characters), a line break in the subject or button, or a `buttonText` for an email without a link. |
| `DELETE /api/email-templates/{type}` | `email-templates.update` | Reset the texts of the language to the built-in ones. `204`, also if the email used them already. |
| `POST /api/email-templates/{type}/test` | `email-templates.update` | Send the email with sample values to the caller's own address; the subject starts with `[Test]`, the link opens the sign-in page and the code is `123456`. Without a body it has the texts a recipient with the language gets, including the fallback to the changed texts of the default language; with a body like `PUT`, those texts, checked like for saving but not saved. `204` once the mail server accepted it; `400` for invalid texts; `409` if email delivery is not configured or the Access Token belongs to no User; `502` if the mail server could not be reached or rejected the email. |

An email is written in the language of its recipient. It uses the changed texts of that language; without them, the changed texts of the default language, in that language; without those, the built-in texts of the recipient's language. The texts are plain text: in the HTML version of an email, texts and values alike are HTML encoded. Changes are recorded as `email-template.updated` and `email-template.reset`, see [Audit events](audit-events.md#event-types).

## Signing keys

The keys that sign ID Tokens, Logout Tokens and JWT Access Tokens, see [Rotate signing keys](../how-to/rotate-signing-keys.md). Private keys are never returned.

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/signing-keys` | `signing-keys.read` | `keyManagement` (`Files` or `Automatic`) and `keys`: with `Automatic`, the keys Authora manages, newest first, including removed ones, then the key files of `AdditionalKeyPaths`; with `Files`, the key files. Each key has `id` (`null` for a key file), `keyId` (the `kid`), `algorithm` (`RS256`), `state` (`Next`, `Active`, `Retired`, `Removed`, `Revoked`, or `Published` for a key file that only verifies), `source` (`Automatic` or `File`), `createdAt`, `activatesAt` (when it signs or signed first), `retiresAt` (when it stopped signing; for the active key when it is due to), `removesAt` (for a retired key, when it leaves the JWKS), `removedAt` and `revokedAt`. The points in time are `null` for key files. |
| `POST /api/signing-keys/rotate` | `signing-keys.rotate` | Start a rotation now: creates a next key that is published at once and signs after `Authora:Oidc:AutomaticKeys:PublishLead`. Returns the new key. `409` with key files, or while a next key is waiting. |
| `POST /api/signing-keys/{id}/revoke` | `signing-keys.rotate` | Emergency: removes the key from the JWKS at once and deletes its private key. If it was the active key, the next key signs from now on, or a new key if there is none, without a lead time; tokens signed with the revoked key stop validating once Clients fetch the JWKS again. `204`; `404` for an unknown key; `409` with key files, or if the key is no longer published. |

## Webhooks

Webhooks send audit events to an HTTPS endpoint, see [Stream audit events](../how-to/stream-audit-events.md). The signing secret is returned only by the responses that create it or rotate it.

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/webhooks` | `webhooks.read` | List the webhooks. |
| `POST /api/webhooks` | `webhooks.manage` | Create one, with `name`, `url`, `eventTypes` (empty for every event) and `outcome` (`Succeeded`, `Failed` or null for both). Returns the Id and the signing secret. |
| `GET /api/webhooks/{id}` | `webhooks.read` | One webhook, without the secret. |
| `PUT /api/webhooks/{id}` | `webhooks.manage` | Change the name, URL, event types and outcome. |
| `POST /api/webhooks/{id}/enable` | `webhooks.manage` | Enable it and reset its count of failures in a row. Only events that occur from now on are delivered. |
| `POST /api/webhooks/{id}/disable` | `webhooks.manage` | Disable it; the reason is `Manual`. |
| `POST /api/webhooks/{id}/rotate-secret` | `webhooks.manage` | Create a new secret and return it. The previous one signs for 24 hours. |
| `POST /api/webhooks/{id}/test` | `webhooks.manage` | Send a `webhook.test` event now and return whether the endpoint accepted it, with its status code or error. Not stored. |
| `GET /api/webhooks/{id}/deliveries` | `webhooks.read` | Deliveries, newest first. Query: `page` (from 1) and `pageSize` (1 to 200, default 50). |
| `DELETE /api/webhooks/{id}` | `webhooks.manage` | Delete the webhook and its deliveries. |

Changes are recorded as `webhook.*` audit events, see [Audit events](audit-events.md#event-types).

## Audit log and health

| Endpoint | Permission | Description |
|---|---|---|
| `GET /api/audit-events` | `audit.read` | Search the audit log, see [Audit events](audit-events.md#search). |
| `GET /api/audit-events/activity` | `audit.read` | Count the events per hour, type and outcome, see [Audit events](audit-events.md#activity). |
| `GET /api/audit-events/export` | `audit.export` | Export the events of a range (at most 31 days) as NDJSON with their chain fields, see [Audit events](audit-events.md#export). Rate limited by `Authora:RateLimiting:AuditExportPermitsPerMinute`. |
| `GET /api/audit-events/verification` | `audit.verify` | Verify the hash chain, see [Audit events](audit-events.md#verification). |
| `GET /health/details` | `health.read` | Full health report, see [Health checks](health-checks.md). |

## Permissions

All Permissions, as returned by `GET /api/permissions`. The System Role `admin` has all of them.

| Area | Permissions |
|---|---|
| Users | `users.read`, `users.create`, `users.update`, `users.delete`, `users.manage-access`, `users.set-password`, `users.reset-mfa`, `users.assign-roles`, `users.assign-api-roles` |
| Groups | `groups.read`, `groups.create`, `groups.update`, `groups.delete`, `groups.manage-members`, `groups.assign-roles`, `groups.assign-api-roles` |
| Roles | `roles.read`, `roles.create`, `roles.update`, `roles.delete`, `roles.grant-permissions` |
| Permissions | `permissions.read` |
| Scopes | `scopes.read`, `scopes.create`, `scopes.update`, `scopes.delete` |
| Clients | `clients.read`, `clients.create`, `clients.update`, `clients.delete`, `clients.manage-secrets`, `clients.manage-first-party` |
| Identity providers | `identity-providers.read`, `identity-providers.manage` |
| Branding | `branding.read`, `branding.update` |
| Sign-in policy | `sign-in-policy.read`, `sign-in-policy.update` |
| Registration | `registration.read`, `registration.update` |
| Email templates | `email-templates.read`, `email-templates.update` |
| Signing keys | `signing-keys.read`, `signing-keys.rotate` |
| Webhooks | `webhooks.read`, `webhooks.manage` |
| Health | `health.read` |
| Audit | `audit.read`, `audit.verify`, `audit.export` |

**`clients.manage-first-party` is equivalent to the administrator Role.** Whoever holds it can make a Client of their own first-party, so it skips the consent screen, and collect the Authorization Codes of any signed-in User, including an administrator, without the User noticing. Only an administrator can grant it, or assign a Role that has it. Give it only to administrators.

**`identity-providers.manage` decides who can sign up.** Whoever holds it can let anyone with an account at a provider sign up. Default Groups are checked like adding a member, and only an administrator can change the Issuer of a provider through which accounts are linked, so it gives no rights its holder does not have; still give it with care.

**`webhooks.manage` sends audit events out.** A webhook sends the events, with the e-mail addresses and IP addresses of their actors, to any URL. Only an administrator can grant it, or assign a Role that has it, and its holder can read every event that a webhook of theirs matches. Give it to administrators only.

**`sign-in-policy.update` decides how everyone signs in.** It can weaken every account, so only an administrator can grant it or assign a Role that has it.

**`registration.update` decides who can get an account.** Turning on registration lets anyone with an email address create one, so only an administrator can grant it or assign a Role that has it.

## Nobody grants more than they hold

A caller who is not an administrator (has no `admin` Role) can never give out more rights than they hold, and can never act on a User who has more rights than they do. "Rights" are the effective Permissions, from direct Roles and Groups.

| Action | Allowed for a caller who is not an administrator, if … |
|---|---|
| `PUT /api/users/{id}/roles/{roleId}` | the Role is not `admin` and has none of `clients.manage-first-party`, `webhooks.manage`, `sign-in-policy.update` and `registration.update`, the caller holds every Permission of the Role, and the rule below holds for the User. |
| `PUT /api/roles/{id}/permissions/{permissionId}` | the caller holds the Permission, and it is none of `clients.manage-first-party`, `webhooks.manage`, `sign-in-policy.update` and `registration.update`. |
| `PUT /api/groups/{id}/roles/{roleId}` | the caller holds every Permission of the Role. |
| `PUT /api/groups/{id}/members/{userId}` | the caller holds every Permission of all Roles of the Group, and the rule below holds for the User. If the Group has API Roles, the caller also holds `groups.assign-api-roles` and is not the User. |
| `PUT /api/users/{id}/api-roles/{apiRoleId}` | the caller is not the User, and the rule below holds for the User. API Roles hold no Permissions, so there is nothing else to compare, but nobody except an administrator gives themselves rights in an application. |
| `DELETE /api/users/{id}/api-roles/{apiRoleId}` | the rule below holds for the User. |
| `PUT /api/groups/{id}/api-roles/{apiRoleId}` | the caller is not a member of the Group, and it is no default Group of an identity provider. |
| `PUT /api/users/{id}`, `DELETE /api/users/{id}`, `POST /api/users/{id}/deactivate`, `/activate`, `/unlock`, `/revoke-sessions`, `/invitation`, `/password-reset`, `PUT /api/users/{id}/password`, `DELETE /api/users/{id}/mfa`, `DELETE /api/users/{id}/passkeys/{passkeyId}`, `DELETE /api/users/{id}/consents/{clientId}`, `DELETE /api/users/{id}/roles/{roleId}` | the User has no `admin` Role and every effective Permission of the User is also held by the caller. |

A caller may act on themselves and on Users with the same rights, except that only an administrator gives themselves API Roles, directly or through a Group. An administrator is never restricted by this rule.

A violation returns `403 Forbidden` with problem details whose `detail` names the reason, e.g. the missing Permissions. It is recorded in the audit log as the event of the attempted change (e.g. `user.password-set`) with outcome `Failed`, see [Audit events](audit-events.md), and logged as event 13001, see [Log events](log-events.md). These changes are serialized with a database lock, so a check stays valid until the change is saved: the target cannot gain the `admin` Role between the check and, say, setting its password.
