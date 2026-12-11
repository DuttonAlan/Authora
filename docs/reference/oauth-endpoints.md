# OAuth endpoints

Authora is an OAuth 2.1 authorization server. This page lists its endpoints and the exact rules for their parameters. OpenID Connect additions (discovery, ID Tokens, UserInfo) are in [OpenID Connect](openid-connect.md).

| Endpoint | Called by | Purpose |
|---|---|---|
| `GET /oauth/authorize` | Browser | Authorization endpoint. |
| `POST /oauth/authorize` | Browser | Submits the consent form. A POST without the consent form's fields is an authorization request sent as a form, see below. |
| `POST /oauth/par` | Client | Pushed authorization request endpoint ([RFC 9126](https://www.rfc-editor.org/rfc/rfc9126)): the Client sends the authorization request from its backend and gets a `request_uri` for the browser. See [Pushed authorization requests](#pushed-authorization-requests). |
| `POST /oauth/token` | Client | Token endpoint: `authorization_code`, `refresh_token` and `client_credentials`, with optional DPoP proofs. See [DPoP](#dpop). |
| `POST /oauth/revoke` | Client | Revocation ([RFC 7009](https://www.rfc-editor.org/rfc/rfc7009)). |
| `POST /oauth/introspect` | Resource server | Introspection ([RFC 7662](https://www.rfc-editor.org/rfc/rfc7662)). |
| `GET/POST /account/login` | Browser | Sign-in page. |
| `GET/POST /account/second-factor` | Browser | Second step of the sign-in for Users with a second factor (a code of the authenticator app, a recovery code or a passkey), and of a step-up. See [Sign-in](#sign-in). |
| `GET /account/step-up` | Browser | A signed-in User completes an additional factor for the current Session. See [Sign-in](#sign-in). |
| `GET/POST /account` | Browser | *Account*: a signed-in User sees their name and Email, changes their First and Last Name and their language, and gets a notice while the Email is not verified. See [Profile and email change](#profile-and-email-change). |
| `GET/POST /account/email` | Browser | A signed-in User changes their own Email after entering their password. See [Profile and email change](#profile-and-email-change). |
| `GET /account/security` | Browser | *Security*: overview of a signed-in User, with how they signed in, whether an authenticator app is set up, how many recovery codes are left and how many passkeys are registered, and links to the password change, the linked accounts and two-step verification. |
| `GET/POST /account/security/authenticator` | Browser | A signed-in User sets up an authenticator app. Needs a recent authentication. See [Authenticator app and recovery codes](#authenticator-app-and-recovery-codes). |
| `GET/POST /account/security/authenticator/remove` | Browser | A signed-in User removes their authenticator app with a current code or a recovery code. Needs a recent authentication. |
| `GET/POST /account/security/recovery-codes` | Browser | A signed-in User sees how many recovery codes are left and generates a new set. Needs a recent authentication. |
| `GET/POST /account/security/passkeys` | Browser | A signed-in User registers, renames and removes passkeys. Needs a recent authentication and JavaScript. See [Passkeys](#passkeys). |
| `GET/POST /account/security/external-accounts` | Browser | *Linked accounts*: a signed-in User sees and unlinks their accounts at external identity providers. Needs a recent authentication. See [External identity providers](#external-identity-providers). |
| `GET /account/security/external-accounts/link/{slug}` | Browser | Starts linking an account at a provider to the signed-in User. Needs a recent authentication. |
| `GET /account/security/external-accounts/complete` | Browser | Links an account at a provider that arrived with the verified Email of a User, once the browser signed in to that User after it arrived, then continues with the original `returnUrl`. The sign-in prompt of the callback page leads here. See [External identity providers](#external-identity-providers). |
| `GET /account/external/{slug}` | Browser | Starts a sign-in through an enabled external identity provider; the buttons of the sign-in page link here with the `returnUrl`. |
| `GET /account/external/{slug}/callback` | Provider (browser) | Redirect URI of Authora at the provider: completes the sign-in, the sign-up or the link. |
| `GET/POST /account/logout` | Browser | Sign-out page. Ends the Session at Authora. |
| `GET/POST /account/password` | Browser | A signed-in User changes their own password. See [Password change](#password-change). |
| `GET/POST /account/invitation` | Browser | The page of an invitation, where a new User chooses their password. See [Invitations](#invitations). |
| `GET/POST /account/forgot-password` | Browser | A User who forgot their password asks for a reset link by email. See [Password reset](#password-reset). |
| `GET/POST /account/reset-password` | Browser | The page of a reset link, where the User chooses a new password. See [Password reset](#password-reset). |
| `GET/POST /account/register` | Browser | A person asks for a link to create their own account. `404` while registration is off. See [Registration](#registration). |
| `GET/POST /account/register/confirm` | Browser | The page of a registration link, where the person creates the account. See [Registration](#registration). |
| `GET/POST /account/consents` | Browser | *Connected applications*: a signed-in User sees and withdraws their Consents. See [Consent](#consent). |
| `GET/POST /oauth/logout` | Browser | End-session endpoint: a Client signs the User out (RP-initiated logout). See [Logout](openid-connect.md#logout). |

## Common rules

- `/oauth/token`, `/oauth/par`, `/oauth/revoke` and `/oauth/introspect` take `application/x-www-form-urlencoded` bodies.
- Errors are JSON: `{"error": "…", "error_description": "…"}`. A failed Client authentication returns `401` with `WWW-Authenticate: Basic`; all other errors return `400`.
- Responses carry `Cache-Control: no-store`.
- **Rate limit:** `/oauth/token`, `/oauth/par` and `/oauth/revoke` (and the sign-in of the admin interface) share one limit per IP address (`Authora:RateLimiting:TokenPermitsPerMinute`, 300 per minute). `/oauth/introspect` has its own (`Authora:RateLimiting:IntrospectionPermitsPerMinute`, 6000 per minute). Requests over a limit get `429 Too Many Requests`.
- **CORS:** `/oauth/token`, `/oauth/par` and `/oauth/revoke` allow the origins (scheme, host and port) of the Redirect URIs of enabled Clients, method `POST`, the headers `Content-Type` and `DPoP`, and no credentials; the page may read the response header `DPoP-Nonce`. `/oauth/introspect`, `/oauth/authorize`, `/oauth/logout` and `/account/*` send no CORS headers.

## Client authentication

| Client type | Authentication at `/oauth/token`, `/oauth/par`, `/oauth/revoke`, `/oauth/introspect` |
|---|---|
| Confidential | `client_secret_basic` (HTTP Basic) or `client_secret_post` (`client_id` and `client_secret` in the body). One active, unexpired Secret must match. Sending both methods is rejected. |
| Public | `client_id` in the body, no Secret. |

A disabled Client cannot obtain tokens, but can still revoke its tokens.

## Authorization request

`GET /oauth/authorize`, or `POST /oauth/authorize` with the parameters as a form (OpenID Connect Core 1.0, Section 3.1.2.1). A POST is answered with a `303 See Other` redirect to the same request as GET: the browser leaves the Session cookie out of a cross-site POST, but sends it with the GET. The parameters then appear in the URL, like those of a GET request.

| Parameter | Rule |
|---|---|
| `client_id` | Required. Unknown or disabled Clients are rejected on an error page. |
| `redirect_uri` | Must exactly match a registered Redirect URI. May be omitted only if exactly one is registered. A wrong value is shown as an error and never redirected to. |
| `response_type` | Required, must be `code`. |
| `code_challenge` | Required, unless PKCE is optional for the Client (see [PKCE](#pkce)). Base64url-encoded SHA-256 hash of the code verifier. |
| `code_challenge_method` | Required with `code_challenge`, must be `S256`. `plain` is rejected. |
| `scope` | Required. Space-separated; every Scope must be allowed for the Client. |
| `state` | Optional. Returned unchanged. |
| `response_mode` | Optional. Only `query`. |
| `nonce`, `prompt`, `max_age`, `acr_values`, `ui_locales` | OpenID Connect parameters, see [OpenID Connect](openid-connect.md#authorization-request). `ui_locales` chooses the language of the pages, see [Languages](openid-connect.md#languages). |
| `resource` | Optional, repeatable (at most 10). The APIs the tokens are meant for, see [Resources](#resources). |
| `dpop_jkt` | Optional. The JWK Thumbprint (43 Base64url characters) of the key the Authorization Code is bound to ([RFC 9449, Section 10](https://www.rfc-editor.org/rfc/rfc9449#section-10)): the code is then only exchanged with a DPoP proof of that key. Another value is rejected with `invalid_request`. See [DPoP](#dpop). |
| `request_uri` | Only a reference from `POST /oauth/par`, sent with `client_id`; all other parameters are then ignored. See [Pushed authorization requests](#pushed-authorization-requests). Any other value is rejected with `request_uri_not_supported`. |

- Unknown parameters are ignored; parameters without a value count as omitted; a parameter sent twice is rejected, except `resource`.
- Until `client_id` and `redirect_uri` are valid, errors are shown to the User. After that, they are sent to the Redirect URI with `error`, `error_description`, `state` and `iss`.
- The request is validated before the User signs in, and again when the consent form is submitted.
- The pages of the request, from the sign-in to the consent screen, are shown in the language chosen as described in [Languages](openid-connect.md#languages): `ui_locales`, the User's chosen language, `Accept-Language`, the default language.

### Consent

| Client | Behavior |
|---|---|
| Third-party (default) | The User is asked the first time. The consent screen shows the Client Name, the Display Name and Description of each Scope, the signed-in User, and where the browser will be sent. *Allow* is remembered as the User's Consent for the Client; later requests for Scopes it contains get the code right away, also with `prompt=none`. A request with a Scope the Consent does not contain shows the screen again, and approving adds the new Scopes. Denying sends `error=access_denied` and changes nothing. |
| First-party | Not asked: a signed-in User gets the code right away, also with `prompt=none`. No Consent is stored, also not when the User approves after `prompt=consent`. |

`prompt=consent` always shows the consent screen. A Consent lasts until it is revoked: by the User at `/account/consents` (*Connected applications*) or by an administrator (`DELETE /api/users/{id}/consents/{clientId}`). Revoking it also revokes the Grants of the User for the Client, so its Access and Refresh Tokens for the User stop working, and an Authorization Code issued before is rejected at the token endpoint (`invalid_grant`), even if the User approves the Client again in the meantime: each code is bound to the Consent it was issued under. Deleting a Scope removes it from every Consent; deleting the User or the Client deletes the Consents.

Marking a Client as first-party needs the Permission `clients.manage-first-party`. While a Client is first-party, no Redirect URI, Post-logout Redirect URI or Scope can be added to it, PKCE cannot be made optional and `client_credentials` cannot be newly allowed (`409 Conflict`). See [Security model](../explanation/security-model.md#first-party-clients).

### PKCE

Every Client must send PKCE by default. An administrator can make it optional for a Confidential Client (`PUT /api/clients/{id}/pkce-optional`, Permission `clients.update`), for OpenID Connect libraries that do not send it. Such a Client must protect its codes with the `nonce` instead (OAuth 2.1, Section 7.5.1), which Authora does not enforce. Public Clients always need PKCE, and it cannot be made optional while a Client is first-party (`409 Conflict`).

| Authorization request of a Client with optional PKCE | Token request |
|---|---|
| With `code_challenge` | Checked as for any other Client: `code_verifier` required and must match. |
| Without `code_challenge` | `code_verifier` must not be sent (`invalid_grant`), so a code obtained without PKCE cannot be injected into a flow that uses it. If PKCE was required again in the meantime, the code is rejected (`invalid_grant`). |

### Response

A `303 See Other` redirect to the Redirect URI with `code`, `state` (if sent) and `iss` ([RFC 9207](https://www.rfc-editor.org/rfc/rfc9207)).

Error codes: `invalid_request`, `unauthorized_client`, `access_denied`, `unsupported_response_type`, `invalid_scope`, `invalid_target`, and the OpenID Connect codes `login_required`, `interaction_required`, `consent_required`, `request_not_supported`, `request_uri_not_supported`, `registration_not_supported`. `invalid_request_uri` (a rejected reference of a pushed request) is only shown to the User.

### Resources

`resource` ([RFC 8707](https://www.rfc-editor.org/rfc/rfc8707)) names the APIs an Access Token is meant for, its **audience**. An API is a Confidential Client with a Resource Identifier (`resourceIdentifier` in the [admin API](admin-api.md#clients)); Authora itself is the resource `{Issuer}/api` and serves the System Scopes (`openid`, `profile`, `email`, `authora.admin`) for the admin API and UserInfo.

- Each value must be the Resource Identifier of an enabled API or `{Issuer}/api`, an absolute URI without fragment, compared character by character. Otherwise: `invalid_target`.
- Every requested Scope that is not a System Scope must be served by one of the resources, and every resource must serve one of the Scopes. Otherwise: `invalid_target`. System Scopes need not be covered: they are approved for the ID Token, but left out of Access Tokens whose audience does not include `{Issuer}/api`.
- The resources are stored with the code and the Grant. The consent screen is unchanged: it is about Scopes, not resources.

### Pushed authorization requests

`POST /oauth/par` ([RFC 9126](https://www.rfc-editor.org/rfc/rfc9126)) lets a Client send the authorization request from its backend instead of through the browser, so the browser can neither read nor change its parameters. Optional by default; it can be required for one Client (`requiresPushedAuthorizationRequests` in the [admin API](admin-api.md#clients)) or for all (`Authora:OAuth:RequirePushedAuthorizationRequests`, see [Configuration](configuration.md#oauth)). Then a request to `/oauth/authorize` without `request_uri` is answered with `invalid_request` at the Redirect URI.

**Request:** the parameters of an [authorization request](#authorization-request) as a form, with [Client authentication](#client-authentication) like at the token endpoint (`client_id` in the body may be left out with `client_secret_basic`). They are validated exactly like at `/oauth/authorize`, but every error is returned as JSON (`400`, or `401 invalid_client`) instead of a redirect. `request_uri` must not be sent (`invalid_request`), `request` is rejected with `request_not_supported`. A DPoP proof in the `DPoP` header (`htu` is `{Issuer}/oauth/par`) binds the code to its key as if `dpop_jkt` had been sent; with both, they must name the same key (`invalid_dpop_proof` otherwise). All names and values together may have at most 8192 characters. Only the parameters of the authorization request are stored, never the Secret.

**Response:** `201 Created`

```json
{
  "request_uri": "urn:ietf:params:oauth:request_uri:…",
  "expires_in": 60
}
```

**Use:** the browser opens `/oauth/authorize?client_id={client_id}&request_uri={request_uri}`. Other query parameters are ignored.

- The `request_uri` must be used within `expires_in` seconds (`Authora:OAuth:PushedAuthorizationRequestLifetime`, 60 by default). Its first use starts the sign-in, which may then take up to 30 minutes: the sign-in, second factor and consent pages return to the same reference. Until the response is sent, the reference is not tied to the browser that opened it first ([RFC 9126, Section 4](https://www.rfc-editor.org/rfc/rfc9126#section-4) allows repeated use while the User reloads or moves through the pages). That is no weaker than a request that is not pushed, whose URL carries the same `state` and `code_challenge`: someone who gets hold of the reference can only produce a code for the Client's Redirect URI, which only the Client can exchange with its PKCE verifier.
- It is **single use**: it is consumed when the authorization response is sent, the code or an error such as `access_denied`. Using it again, after it expired, with another `client_id` or without `client_id` shows an error page (`invalid_request_uri`) and sends nothing to the Client, because the Redirect URI is not trusted for an unknown reference.
- The stored parameters are validated again on every use, so a Client that was disabled or lost a Scope in the meantime gets the error like any other request.
- `prompt=login`, `prompt=select_account` and `max_age` are satisfied by a sign-in after the first use of the reference.
- Authora stores the request with only a hash of the `request_uri`, and deletes it once it is used or expired (see [Configuration](configuration.md#cleanup)).

## Token request

`POST /oauth/token`

All three grant types accept `resource` (repeatable, at most 10):

| Access Token | Audience | Scopes |
|---|---|---|
| With `resource` | The named resources. For `authorization_code` and `refresh_token` they must be among the resources of the authorization request, if it named any (downscoping); otherwise each must serve one of the Grant's Scopes. For `client_credentials` each must serve one of the requested Scopes. | Cut to the Scopes the audience serves; `scope` in the response shows the cut list. |
| Without `resource`, Grant with resources | All resources of the Grant that still serve one of its Scopes. | Cut likewise. |
| Without `resource`, Grant without resources | Every Client that serves one of the token's Scopes, except APIs that require the resource parameter, plus `{Issuer}/api` if the token has a System Scope. Computed and stored when the token is issued. | Unchanged. |

A value that is no enabled API, was not approved, serves none of the Scopes, or leaves no Scope at all is rejected with `invalid_target`. A rejected refresh request does not use up the Refresh Token. With `client_credentials` and `resource` but without `scope`, the token gets every Scope the Client is allowed that the named APIs serve.

### `grant_type=authorization_code`

| Parameter | Rule |
|---|---|
| `code` | Required. Single use; valid for `Authora:OAuth:AuthorizationCodeLifetime` (1 minute), and only while the Session in which the User approved the request is active: after the User signs out, the code gets `invalid_grant`. A code bound with `dpop_jkt` needs a DPoP proof of that key (`invalid_grant` otherwise, without using it up or counting as reuse). |
| `code_verifier` | Required if the authorization request had a `code_challenge`, and must match it. Otherwise must not be sent, see [PKCE](#pkce). |
| `redirect_uri` | Required if it was sent in the authorization request, and then identical. |
| Client authentication | See above. Must be the Client the code was issued to. |

### `grant_type=refresh_token`

| Parameter | Rule |
|---|---|
| `refresh_token` | Required. Single use: the response contains a new Refresh Token. A DPoP-bound Refresh Token needs a DPoP proof of its key (`invalid_grant` otherwise, without using it up). |
| `scope` | Optional. Narrows the Scopes of the new Access Token; can never widen them. |

The Client must be allowed the Grant Type `refresh_token`.

### `grant_type=client_credentials`

A **Confidential** Client obtains an Access Token for itself, without a User ([RFC 6749, Section 4.4](https://www.rfc-editor.org/rfc/rfc6749#section-4.4)), e.g. a backend service that calls an API.

| Parameter | Rule |
|---|---|
| `scope` | Optional. Every Scope must be allowed for the Client and must not be a System Scope (`openid`, `profile`, `email`, `authora.admin`), because they all need a User. Without `scope`, the token gets all Scopes the Client is allowed, except System Scopes; if their names are longer than 4000 characters together, the request fails with `invalid_scope`. |
| Client authentication | Required, with a Secret (`client_secret_basic` or `client_secret_post`). |

- The Client must be allowed the Grant Type `client_credentials`. It is never allowed by default, only Confidential Clients can be allowed it, and not while they are first-party.
- The response has no `refresh_token` and no `id_token`: the Client asks for a new token when the old one expires. The token lives for the Client's Access Token lifetime.
- Every issued token is recorded as the audit event `client.token-issued`.
- Introspection reports the Client as `sub`. UserInfo (`401 invalid_token`) and the admin API (`401`) reject the token.

### Response

```json
{
  "access_token": "…",
  "token_type": "Bearer",
  "expires_in": 3600,
  "refresh_token": "…",
  "scope": "openid orders.read",
  "id_token": "…"
}
```

- `refresh_token` only if the Client is allowed the Grant Type `refresh_token`, and never for `client_credentials`.
- `id_token` only when exchanging a code whose Scopes include `openid`, and `openid` is still allowed for the Client. Refreshing returns no ID Token.
- Scopes an administrator disallowed for the Client since the code was issued are dropped.
- `scope` lists the Scopes of the Access Token, cut to its audience when resources were named. The ID Token is issued for the approved Scopes, so it is also issued when `openid` was cut from the Access Token.
- `access_token` is opaque, or a JWT for an audience of exactly one API that chose JWTs, see [JWT Access Tokens](#jwt-access-tokens). `token_type` is `DPoP` if the request carried a DPoP proof, see [DPoP](#dpop), and `Bearer` otherwise, for both formats. `expires_in` is the Client's `accessTokenTTL`, for a JWT at most the API's `maxAccessTokenLifetime`, and never beyond the end of the Grant.

Error codes: `invalid_request`, `invalid_client`, `invalid_grant`, `unauthorized_client`, `unsupported_grant_type`, `invalid_scope`, `invalid_target`, `invalid_dpop_proof`, `use_dpop_nonce`.

### DPoP

A token request may carry a DPoP proof ([RFC 9449](https://www.rfc-editor.org/rfc/rfc9449)) in the `DPoP` header: a JWT signed with a key of the Client. The Access Token is then **bound** to that key (`token_type: DPoP`) and only accepted with a proof of the same key. See [Bind tokens with DPoP](../how-to/bind-tokens-with-dpop.md).

| Check | Rule |
|---|---|
| Header | Sent exactly once. |
| `typ` | `dpop+jwt`. |
| `alg` | `ES256` (P-256), `ES384` (P-384), `RS256` or `PS256` (RSA, 2048 to 8192 bits), matching the key. |
| `jwk` | The public key, without private or symmetric members (`d`, `p`, `q`, `dp`, `dq`, `qi`, `oth`, `k`). The signature must verify with it. |
| `htm`, `htu` | The method and URL of the request. `htu` is compared without query and fragment, after normalizing scheme, host and default port, with the URL below the Issuer (e.g. `{Issuer}/oauth/token`), so it works behind a reverse proxy. |
| `iat` | At most `Authora:Dpop:ProofLifetime` (60 seconds) before or after the server's time. |
| `jti` | Required. Each proof is accepted **once**: its key and `jti` are recorded in the database until `iat` plus the lifetime, so a replay is rejected also at another instance. |
| `nonce` | Only with `Authora:Dpop:RequireNonce`: a nonce Authora issued in the `DPoP-Nonce` header, at most 10 minutes old. Missing or invalid: `use_dpop_nonce` with a new nonce in `DPoP-Nonce`. With required nonces, every response of `/oauth/token` and `/oauth/par` carries the current one. |

- A failed check is answered with `400 invalid_dpop_proof` **before** the code or Refresh Token is used, so the Client can retry.
- A Client with `requiresDpop` (see [admin API](admin-api.md#clients)) must send a proof with every token request (`invalid_dpop_proof` otherwise). Without the setting, a request without a proof gets a Bearer token.
- **Refresh Tokens of Public Clients** issued with a proof are bound to its key too; refreshing needs a proof of that key, and the new Refresh Token keeps the binding. A Public Client's unbound Refresh Token becomes bound with the first refresh that carries a proof. Refresh Tokens of Confidential Clients are never bound.
- `dpop_jkt` at `/oauth/authorize`, or a proof at `/oauth/par`, binds the **Authorization Code** to a key; exchanging it needs a proof of that key (`invalid_grant`). A bound code or Refresh Token sent without a proof of its key is rejected before it is used and before reuse detection, so someone who stole it, even after it was used, can neither use it up nor revoke the Grant.
- A bound Access Token has `cnf: {"jkt": "…"}` in introspection responses and JWT Access Tokens. UserInfo and the admin API accept it only as `Authorization: DPoP` with a proof that also has `ath`, the Base64url SHA-256 hash of the token; see [UserInfo](openid-connect.md#userinfo).
- Replays are logged (22002) and recorded as the audit event `oauth.dpop-proof-replayed`.

### JWT Access Tokens

An API (`accessTokenFormat: Jwt` in the [admin API](admin-api.md#clients)) receives Access Tokens as JWTs ([RFC 9068](https://www.rfc-editor.org/rfc/rfc9068)) when the token's audience is **exactly that API**, i.e. `resource` named only it, in the token request or, without one there, in the authorization request. Every other audience gets an opaque token: several resources, `{Issuer}/api` (so the admin API, UserInfo and the admin interface always get opaque tokens), and the audience of a token requested without `resource`, even if only one API serves its Scopes. A disabled API gets opaque tokens too, e.g. when a Grant that named it is refreshed, so disabling it ends access it would otherwise check offline. All grant types, including `refresh_token` (each refresh issues a new JWT) and `client_credentials`.

- **Header:** `alg: RS256`, `typ: at+jwt`, and the `kid` of the current ID Token signing key, published in the [JWKS](openid-connect.md#signing-keys-and-jwks).
- **Claims:** `iss` (the Issuer), `sub` (the User Id, or the Client Id for `client_credentials`), `aud` (the API's Resource Identifier, a string), `client_id`, `iat`, `exp`, `jti` (the Id of the stored token), `scope` (only the Scopes the API serves), and with a User `auth_time`, `acr` and `amr` of the sign-in the Grant was approved in (as in ID Tokens; `auth_time` is missing for Grants created before the migration `JwtAccessTokens`). With a User also `roles` (the User's [API Roles](admin-api.md#api-roles) of this API) and, if the Grant has the Scope `groups`, `groups` (the User's released Groups), both arrays read when the token is issued and omitted when empty: a change reaches the API with the next token. A DPoP-bound token has `cnf` with the `jkt` of its key ([DPoP](#dpop)). No identity claims such as `email` or `name`, and never Authora's admin Roles or Permissions.
- **Lifetime:** the shorter of the Client's `accessTokenTTL` and the API's `maxAccessTokenLifetime` (900 seconds by default), and never beyond the end of the Grant.
- **Storage:** stored as a hash like opaque tokens, so [revocation](#revocation), Grant revocation and [introspection](#introspection) work the same. An API that checks the token offline sees a revocation only when the token expires.

See [Validate JWT Access Tokens](../how-to/validate-jwt-access-tokens.md) for the checks an API must make.

## Revocation

`POST /oauth/revoke` with `token` and optionally `token_type_hint` (`access_token` or `refresh_token`), plus Client authentication.

- Revoking a **Refresh Token** revokes its whole Grant: all Access and Refresh Tokens issued from it.
- Revoking an **Access Token** revokes only that token.
- A Client can only revoke its own tokens. Unknown tokens and tokens of other Clients are answered with `200` and left unchanged, so the endpoint does not reveal whether a token exists.

## Introspection

`POST /oauth/introspect` with `token` and optionally `token_type_hint`, authenticated as an enabled **Confidential** Client.

| Token | Reported active to |
|---|---|
| Access Token | The Client it was issued to, with all its Scopes; and a Client in the token's audience (see [Token request](#token-request)) that serves at least one of its Scopes, with only the served Scopes in `scope`. A Client that serves one of the Scopes but is not in the audience sees the token as inactive. |
| Refresh Token | Only the Client it was issued to. |

Active response members: `active`, `scope`, `client_id`, `sub` (the User Id, or the Client Id for a token the Client obtained for itself with `client_credentials`, then equal to `client_id`), `token_type` (`DPoP` for a DPoP-bound Access Token, `Bearer` for other Access Tokens, omitted for Refresh Tokens), `exp`, `iat`, `iss`, and for Access Tokens `aud`: always an array of the audience's Resource Identifiers (`{Issuer}/api` for Authora, the Client Id for a Client without Resource Identifier), omitted if empty. A DPoP-bound Access Token also has `cnf: {"jkt": "…"}`, the JWK Thumbprint of its key: the API must accept it only with a DPoP proof of that key ([RFC 9449, Section 6.2](https://www.rfc-editor.org/rfc/rfc9449#section-6.2)). Every other case returns only `{"active": false}`.

Active Access Tokens of a User can also carry two claims for the authorization of applications, read **when the token is introspected**, so a change to an assignment takes effect at the next call; both are arrays and omitted when empty:

- `roles`: the User's [API Roles](admin-api.md#api-roles) of the calling Client, only if it is an API (has a Resource Identifier) in the token's audience. Another API in the audience never sees them, and Authora's admin Roles and Permissions are never included.
- `groups`: the Names of the User's Groups that are released to applications, if the token's Grant has the Scope `groups` and the Client is still allowed it. A token meant only for an API does not list `groups` in its `scope`, because APIs never serve System Scopes, but carries the claim all the same.

Tokens without a User (`client_credentials`) and Refresh Tokens carry neither.

The audience is stored when the token is issued: an API that starts serving a Scope, or gets a Resource Identifier, does not see tokens issued before. The admin API and UserInfo accept only tokens with `{Issuer}/api` in their audience (`401 invalid_token` otherwise).

A token is active only if:

1. it exists, is not expired and not revoked;
2. its Grant is neither revoked nor expired;
3. its Client exists and is enabled;
4. its User, if it has one, can sign in (active, has a password) and still has the security stamp the Grant was created with.

## Sign-in

`/account/login` accepts an Email and a password.

- Every failure shows the same message. Unknown Emails still verify a password, so the response time does not reveal whether an account exists.
- After `Authora:SignIn:MaxFailedAttempts` (5) failures in a row, the User is locked out for `Authora:SignIn:LockoutDuration` (15 minutes).
- A browser in which the User completed a sign-in within the last 180 days (cookie `__Host-authora_device`) counts its failures on its own. Someone who enters wrong passwords elsewhere therefore locks out only browsers the User has not used yet. The cookie never replaces the password or the second factor.
- Sign-in attempts are rate-limited per IP address (10 per minute).
- Every sign-in starts a new Session and ends the previous Session of the browser. The Session records its authentication methods (RFC 8176, `pwd` for the password) and when the User last authenticated, which every Authorization Code issued in it carries on (`auth_time` in the ID Token).

A User who has enrolled a second factor gets no Session for the password alone. The correct password starts a pending sign-in in the cookie `__Host-authora_pending_sign_in` and redirects to `/account/second-factor`, with the same `returnUrl`:

- The pending sign-in lasts `Authora:SignIn:PendingSignInLifetime` (5 minutes), can be completed only once, and only while the User's security stamp is unchanged. Otherwise the page asks the User to sign in again.
- A wrong second factor counts towards the same lockout as a wrong password; the failed attempts are only reset once the sign-in is complete. Submissions share the sign-in rate limit.
- Once the factor is correct, the Session starts with both methods, e.g. `pwd otp` or `pwd hwk`, and the browser returns to `returnUrl`.
- A password reset by email never signs in and never skips the second factor.

`/account/step-up` starts the same second step for a signed-in User whose Session lacks one of their enrolled factors, and returns to a local `returnUrl` afterwards. Completing it adds the method to the Session, sets its authentication time to now and gives it a new Session token; the old token stops working. Without a missing factor, the page says there is nothing to confirm.

Account changes that need a recent authentication (setting up or removing the authenticator app, generating recovery codes, registering, renaming or removing passkeys) send a User who authenticated longer than `Authora:SignIn:RecentAuthenticationWindow` (10 minutes) ago to the sign-in page and back.

The [sign-in policy](../how-to/configure-sign-in.md) decides what `/account/login` offers:

- **Code by email** (`/account/email-code`): 6 digits, 5 attempts, `Authora:SignIn:EmailCodeLifetime`, only in the browser that asked for it. The pages look the same whether or not an account exists. Wrong codes count towards the lockout. The Session records `email`.
- **Passkey alone**: user verification is required, and the Session records `hwk` or `swk` and `mfa`. A lockout does not apply, because a passkey cannot be guessed.
- **Code after the password**: for Users without a second factor. The Session records `pwd email`, which is a single factor.

### Authenticator app and recovery codes

The second factor is an authenticator app with time-based one-time passwords (TOTP, [RFC 6238](https://www.rfc-editor.org/rfc/rfc6238): HMAC-SHA-1, 6 digits, 30-second steps). Users without one sign in with the password alone.

- **Setup** at `/account/security/authenticator`: the page shows the secret as a QR code of an `otpauth://totp/{IssuerName}:{Email}?secret=…&issuer=…` URI, drawn on the server as inline SVG, and as Base32 text to type in. The setup counts only once the User enters a first valid code, within 15 minutes; reloading the page keeps the same secret meanwhile. A wrong first code does not count towards the lockout. A User who already has another second factor, e.g. a passkey, must have completed one in the Session, and is sent to the step-up otherwise. `{IssuerName}` is `Authora:Mfa:IssuerName`.
- **Recovery codes**: confirming the setup shows 10 single-use codes once, of 16 characters in groups of four (`7KQM-2WXF-HN4P-9TRB`; case, spaces and dashes do not matter). Only their SHA-256 hashes are stored. `/account/security/recovery-codes` shows how many are left and generates a new set, which replaces the previous one. Generating needs a Session in which the User completed a second factor; a Session signed in with the password alone, e.g. one from before the setup, is sent to `/account/step-up` first, so it cannot get codes and use one to remove the app. Users who have only passkeys get recovery codes too, see [Passkeys](#passkeys).
- **Sign-in**: `/account/second-factor` accepts a code of the app for the current time step and one step before and after, or a recovery code instead. Either way the Session records `otp`. A code is used up when it is accepted: the same code, or any code of an earlier time step, is rejected afterwards (replay). Wrong and replayed codes count towards the lockout like a wrong password and share the sign-in rate limit.
- **Removal** at `/account/security/authenticator/remove` needs a current code or a recovery code; a wrong one counts towards the lockout. It deletes the app, and the recovery codes unless the User has a passkey, and ends every other Session and every Grant of the User; the Session it was removed in stays valid.
- Administrators see the state and reset it through the [admin API](admin-api.md#users) (`users.reset-mfa`).
- The secret is stored encrypted with ASP.NET Core Data Protection, so the key ring must be kept and backed up, see [Persist Data Protection keys](../how-to/persist-data-protection-keys.md).

### Passkeys

Passkeys ([WebAuthn Level 2](https://www.w3.org/TR/webauthn-2/)) are a second factor next to the authenticator app, not a replacement for the password. The relying party Id is the host of `Authora:OAuth:Issuer`, and responses are only accepted from the Issuer's origin, so a passkey works only on Authora's own pages over HTTPS and stops working if the Issuer moves to another host. The browser calls run in `/js/passkeys.js`; the pages that load it allow scripts of their own origin, see [HTTP security](http-security.md#headers).

- **Registration** at `/account/security/passkeys`: the User names the passkey (1 to 64 characters), the script fetches the options (`POST ?handler=RegistrationOptions`), the browser creates the passkey, and the page verifies the response (`POST ?handler=Register`). User verification and discoverable credentials are *preferred*, no attestation is requested, and the User's existing passkeys are excluded. Stored: credential Id, COSE public key, signature counter, AAGUID, transports, backup flags, name, and when it was created and last used. A User has at most 20 passkeys.
- **Challenges** are 32 random bytes, stored only as SHA-256 hashes, bound to the User and the ceremony (registration or sign-in), valid for 5 minutes and consumed before the response is verified, so a response is accepted at most once. Expired challenges are deleted by the cleanup.
- **Sign-in**: `/account/second-factor` offers *Use a passkey* when the User has one; the script fetches the options for the pending sign-in (`POST ?handler=PasskeyOptions`, only the User's passkeys allowed) and posts the response as the second factor (`Method=hwk`). The Session records `hwk` for a device-bound passkey and `swk` for one that may be synced (the backup-eligible flag), both reaching `acr` `phr`. A rejected response counts towards the lockout like a wrong code.
- **Signature counter**: a response whose counter did not increase is rejected, since it may come from a cloned authenticator (log event 17007); authenticators that do not count report 0, which is accepted.
- **Changes**: renaming, and removing (which ends every other Session and every Grant of the User) happen on the same page. If the User has a second factor, the Session must have completed one, otherwise the User steps up first; a Session signed in with the password alone, e.g. from before the first passkey, therefore cannot add or remove passkeys.
- Administrators see the passkeys and remove one or all through the [admin API](admin-api.md#users) (`users.reset-mfa`). 
- **Recovery codes**: a User without any unused recovery code gets 10 when they register a passkey, shown once. The second step then also accepts a recovery code, which records `otp` and does not reach `phr`. Users who registered their passkeys before this existed generate codes at `/account/security/recovery-codes`. Removing the last second factor deletes the codes.

`/account/logout` revokes the Session on the server and deletes the cookie. Applications sign Users out through the end-session endpoint `/oauth/logout` instead, see [Logout](openid-connect.md#logout).

### External identity providers

Enabled providers (see [Add an external identity provider](../how-to/add-an-external-identity-provider.md)) appear on `/account/login` as links to `/account/external/{slug}?returnUrl=…`, links rather than forms, so no form has to lead to another site.

- Starting creates `state`, `nonce` and a PKCE `S256` code verifier and keeps them, with the provider and the `returnUrl`, in the encrypted cookie `__Host-authora_external_sign_in` (`HttpOnly`, `Secure`, `SameSite=Lax`, 10 minutes). The response at `/account/external/{slug}/callback` deletes it, so a flow is completed at most once, and a new flow in the same browser replaces a running one.
- The response must carry the `state` of the cookie, and an `iss` parameter, if the provider sends one, must name its Issuer. Authora redeems the code (`client_secret_basic`, `client_secret_post` if the provider lists only that, or the Client Id alone without a Client Secret) and verifies the ID Token, see [Standards](standards.md#supported).
- The account is found by the provider and its `sub`, never by its Email. Then the rules of a password sign-in apply: the User must be able to sign in and not be locked out. Without a second factor, the Session starts with the method `fed`; with one, a pending sign-in with `fed` starts, and the callback page continues to `/account/second-factor` with a navigation of its own (the cookie of the pending sign-in is `SameSite=Strict`, which browsers do not send on a redirect that started at the provider). The Session then has e.g. `fed otp`.
- An account that is not linked is resolved in this order. (1) If a User has its Email and the provider marked it verified, nothing is linked yet: the page says "An account with this email already exists. Sign in to link it." and keeps the provider, the `sub`, the Email, the User and the `returnUrl` in the encrypted cookie `__Host-authora_external_link` (`HttpOnly`, `Secure`, `SameSite=Lax`, 15 minutes). Its link leads to `/account/login?returnUrl=/account/security/external-accounts/complete`; after a sign-in to that User with the password and the second factor, if set up (or another linked provider), that page links the account (`external-identity.linked`, `via sign-in prompt`), deletes the cookie and continues with the original `returnUrl`. A Session that authenticated before the account arrived is sent to sign in again; a sign-in to another User links nothing and deletes the cookie. (2) Otherwise, if the provider allows sign-up, the Email is verified and its domain allowed (for Google the `hd` claim), a User without a password is created with the Email marked verified, `given_name` and `family_name` (or the part of the Email before `@`), the default Groups and the account linked, and signed in as above. (3) Otherwise the page says "Sign-in with *Name* is not possible for this account."
- A failed check or an error of the provider shows a message; the reason is only in the audit and the server log. The start, link, callback and complete pages are rate-limited per IP address for every request, also `GET` (`Authora:RateLimiting:SignInPermitsPerMinute`, with a counter of their own).
- Linking (`/account/security/external-accounts/link/{slug}`) needs a recent authentication and is bound to the Session: the response must arrive in the same Session. An account at a provider is linked to at most one User, and a User has at most one account per provider. The link stores the `sub` and the Email the provider reported, for display only.

## Password change

`/account/password` lets a signed-in User change their own password. Without a Session, it redirects to the sign-in page and back. An optional local `returnUrl` is offered as a link afterwards (the admin interface uses it).

A User without a password, e.g. one who signed up through an external identity provider, *sets* one on the same page instead: there is no current password to enter, so it needs a recent authentication (`Authora:SignIn:RecentAuthenticationWindow`), otherwise it redirects to the sign-in page. Like a change, it ends every other Session and is recorded as `account.password-changed` (Details `First password set, …`). Until then the password sign-in fails for such a User exactly like a wrong password.

- The User enters the current password and the new one twice. The new password follows the same policy as the admin API: 12 to 128 characters, and not one of the 10,000 most common passwords of that length, which come with Authora.
- A wrong current password counts as a failed sign-in: after `Authora:SignIn:MaxFailedAttempts` (5) in a row, the User is locked out for `Authora:SignIn:LockoutDuration`, here and at sign-in.
- Attempts share the sign-in rate limit per IP address (`Authora:RateLimiting:SignInPermitsPerMinute`).
- The new password rotates the User's security stamp: every other Session and every Grant of the User, with its Access and Refresh Tokens, ends at once. The Session the password was changed in stays valid.
- If email delivery is configured, the User gets an email about the change. A failed delivery does not undo the change (log event 5011).
- Recorded as audit event `account.password-changed`.

## Invitations

A User created without a password gets an email with a link to `/account/invitation?token=…`, where they choose it. They then sign in as usual.

- Needs email delivery. The email is sent before the admin API answers, so the administrator sees if it failed.
- Choosing the password also verifies the Email, because the link only goes to that address. No separate verification link is sent.
- The link works for `Authora:Invitations:LinkLifetime` (7 days) and only once. A newer invitation replaces older ones, and a link stops working if the User's Email or security stamp changes (password set, deactivation, "sign out everywhere"). Assigning Roles or Groups does not affect it. Opening the link does not use it up, so mail scanners that follow links do not break it.
- If an administrator changes the Email of an invited User, a new invitation goes to the new address.
- An invited User can also choose a password with **Forgot password?**. The Email then stays unverified until they confirm it.
- An account at an identity provider can be linked only after the first sign-in with the password.
- An invited administrator counts as an administrator only once they have a password, so the last one who can sign in cannot be removed before that.
- Submissions share the rate limit of the password reset pages.
- Recorded as audit events `user.invitation-sent` and `account.invitation-accepted`.

## Password reset

A User who forgot their password follows **Forgot password?** on the sign-in page to `/account/forgot-password` and enters their Email. The link in the email opens `/account/reset-password?token=…`, where they choose a new password. Administrators can send the same link with `POST /api/users/{id}/password-reset`, see [Admin API](admin-api.md#users). Settings: [Password reset](configuration.md#password-reset).

- Offered only with email delivery configured and `Authora:PasswordReset:SelfServiceEnabled` (default `true`); otherwise **Forgot password?** is hidden and `/account/forgot-password` returns `404`.
- Every address gets the same answer, whether or not an account has it. The page only queues the request; the address is looked up and the email sent in the background, so neither the page nor the response time reveals whether an account exists. Deactivated Users get no link. While the queue is full (1,000 requests), requests are dropped without counting towards the limit per address (log event 14024).
- At most `Authora:PasswordReset:MaxEmailsPerHour` (3) links per address and hour. Submissions of both pages share a rate limit per IP address (`Authora:RateLimiting:PasswordResetPermitsPerMinute`, 5).
- The link works for `Authora:PasswordReset:LinkLifetime` (30 minutes) and only once. A newer link replaces older ones, and a link stops working if the User's Email or security stamp changes (password changed or set by an administrator, deactivation, "sign out everywhere"). Opening the link does not use it up, so mail scanners that follow links do not break it; setting the password does. An invalid new password does not use it up either.
- The new password follows the usual policy (12 to 128 characters, not a common one). It rotates the User's security stamp: every Session and every Grant of the User, with its Access and Refresh Tokens, ends. A lockout ends too. The User then signs in with the new password.
- The User gets an email that the password was reset.
- Recorded as audit events `account.password-reset-requested` and `account.password-reset` (and `user.password-reset-sent` for links sent by an administrator).

## Registration

While self-registration is on (see [Allow self-registration](../how-to/allow-self-registration.md)), the sign-in page links to `/account/register` with its `returnUrl`. The person enters their Email and name; the link in the email opens `/account/register/confirm?token=…`, where they create the account. Settings: [Registration](configuration.md#registration).

- Offered only while the registration policy is on and email delivery is configured; otherwise the link is hidden and both pages return `404`. Links sent earlier stop working while it is off.
- Every address gets the same answer. The page only queues the request; the address is looked up and the email sent in the background. A new address gets the link; an address that already has an account gets an email that says so, with links to sign in and to **Forgot password?**, and nothing is stored. While the queue is full (1,000 requests), requests are dropped (log event 14031).
- No User exists until the link is used: the registration is kept in `auth.registration_requests`, with only the hash of the token, and deleted by the cleanup once it expired. An unfinished registration does not take the Email.
- At most `Authora:Registration:MaxEmailsPerHour` (3) registration emails per address and hour. Submissions of both pages share a rate limit per IP address (`Authora:RateLimiting:RegistrationPermitsPerMinute`, 5).
- The link works for `Authora:Registration:LinkLifetime` (24 hours) and only once. Opening it does not use it up, so mail scanners that follow links do not create the account; the form does. Several links for one address can exist; the first one used creates the User and the others stop working. If an account with the address was created meanwhile, nothing is created.
- The email is written in the language of the registration page, and the new User keeps that language as their own (`locale`), so later emails, e.g. the approval, use it too. The notice to an address that has an account uses the language its User chose, otherwise the one of the page.
- With passwords on in the [sign-in policy](admin-api.md#sign-in-policy), the person chooses one (the usual policy: 12 to 128 characters, not a common one; an invalid one does not use up the link). With passwords off, they confirm without one and sign in later with a code by email or a passkey.
- The Email of the new User is verified. Without approval, they are signed in like after a code by email: a second factor is asked for or set up as the sign-in policy requires, then the browser continues to the stored `returnUrl` (e.g. the authorization request it came from) or to `/account`.
- With approval, the User is created in the state `PendingApproval` and nobody is signed in. Every way to sign in refuses them like a deactivated User, with the same message. An administrator approves them (`POST /api/users/{id}/approve`), which sends them an email, or deletes them.
- Recorded as audit events `user.registered` and `user.approved`. Requests and their emails are only logged (29002 – 29004).

## Profile and email change

A signed-in User manages their own name and Email at `/account`.

- **Name**: the First and Last Name (each 1 to 50 characters, trimmed) are saved with the Session alone, because they are not used to sign in. Applications get the new name with the next ID Token or UserInfo request. Recorded as audit event `account.profile-updated` with the changed fields; a save without a change records nothing.
- **Language**: the language of the pages and emails, one of the offered ones (`Authora:Localization:Languages`), or *Same as the browser* to follow `Accept-Language`. Saved with the Session alone and released as the `locale` claim with the Scope `profile`. The page is shown again in the new language. Recorded as `account.profile-updated` with `Fields: Language (de)`.
- **Email**: changed at `/account/email` with the current password, because whoever controls the address can reset the password. A wrong password counts as a failed sign-in towards the lockout, and the page shares the rate limit of the sign-in page (`Authora:RateLimiting:SignInPermitsPerMinute`). Users without a password (signed up through an identity provider) set one first.
- The new address must not belong to another User, and is not verified until the User opens the link sent to it (sent with email delivery configured, even if `Authora:EmailVerification:SendAutomatically` is `false`; but only up to `Authora:EmailVerification:MaxEmailsPerHour` links per hour, counting all verification links of the User; beyond it, the Email is changed without a link, the page says so, and the User requests one later). A change of upper and lower case only keeps the verification. The old address gets a notice of the change, so its owner notices if someone else made it.
- The User signs in with the new address right away. Sessions and tokens stay valid; open password reset and verification links stop working, because they are bound to the address.
- Recorded as audit event `account.email-changed` (failed: wrong password, locked out, address used by another User). The addresses are not recorded.

## Email verification

A User confirms that they receive email at their address with a link to `/account/verify-email?token=…`. Once confirmed, `email_verified` is `true` in ID Tokens and at UserInfo, see [OpenID Connect](openid-connect.md#scopes-and-claims). Settings: [Email verification](configuration.md#email-verification).

- With email delivery configured, the link is sent in the background when an administrator creates a User with a password and when they change a User's Email to a different address, unless `Authora:EmailVerification:SendAutomatically` is `false` or the User is deactivated. A delivery failure does not fail the change; it is only logged (log event 14004). Administrators can send another link with `POST /api/users/{id}/email-verification`, or mark the address as verified without a link with `POST /api/users/{id}/email-verified`, see [Admin API](admin-api.md#users).
- A signed-in User whose Email is not verified requests a new link at `/account/email-verification`. `/account` and the page after a sign-in without a return URL (`/account/login`) show a notice with a **Send a new link** button that submits to it. The email is sent before the page answers, so a delivery failure is shown; earlier links stop working. Offered only with email delivery configured; otherwise there is no notice and the page returns `404`.
- At most `Authora:EmailVerification:MaxEmailsPerHour` (3) links per User and hour, counting links sent automatically or by an administrator; further requests send nothing and say so. Requests also have their own rate limit per IP address (`Authora:RateLimiting:EmailVerificationPermitsPerMinute`, 5).
- Changing the Email to a different address, by an administrator or by the User at `/account/email`, makes it unverified again; a change of upper and lower case only keeps the verification. Deleting a User removes it.
- Opening the link only shows a **Confirm email address** button, so mail scanners that follow links do not use it up; submitting it does. No sign-in is needed: the link itself proves that whoever opens it receives the email.
- The link works for `Authora:EmailVerification:LinkLifetime` (24 hours) and only once. A newer link replaces older ones, and a link stops working if the User's Email or security stamp changes (password changed or set by an administrator, deactivation, "sign out everywhere"), the User is deactivated, or an administrator marks the address as verified.
- Submissions of `/account/verify-email` share the rate limit of the password reset pages (`Authora:RateLimiting:PasswordResetPermitsPerMinute`, 5 per IP address).
- Recorded as audit events `user.email-verification-sent`, `account.email-verification-requested` and `account.email-verified` (and `user.email-marked-verified` when an administrator marks the address).

## Events that invalidate tokens

| Event | Effect |
|---|---|
| A token is revoked at `/oauth/revoke` | That Access Token, or the whole Grant for a Refresh Token |
| An Authorization Code or Refresh Token is used a second time | The whole Grant |
| The Grant reaches `Authora:OAuth:GrantLifetime` | The whole Grant |
| A Client is disabled | All Grants of the Client. Enabling it again does not restore them. |
| The User or an administrator revokes the User's Consent for a Client | All Grants of the User for that Client, and codes issued for it before |
| A Client is deleted | All codes and Grants of the Client |
| A User is deactivated or deleted, gets a new password, or is signed out everywhere | All Sessions and tokens of the User |
