# Standards and limitations

## Supported

| Specification | Support |
|---|---|
| [OAuth 2.1](https://datatracker.ietf.org/doc/draft-ietf-oauth-v2-1/) | Authorization Code grant with PKCE, Refresh Token grant with rotation, Client Credentials grant for Confidential Clients (opt-in per Client, no User, no Refresh Token). No implicit or password grant. |
| [RFC 7636](https://www.rfc-editor.org/rfc/rfc7636) PKCE | Required for every Client, unless an administrator makes it optional for a Confidential Client; `S256` only. |
| [RFC 7009](https://www.rfc-editor.org/rfc/rfc7009) Token Revocation | Access and Refresh Tokens. |
| [RFC 7662](https://www.rfc-editor.org/rfc/rfc7662) Token Introspection | For the Client the token was issued to, and Confidential Clients in its audience that serve one of its Scopes; `aud` as an array of Resource Identifiers. |
| [RFC 8707](https://www.rfc-editor.org/rfc/rfc8707) Resource Indicators | `resource` (repeatable) at the authorization and token endpoints for all grant types, with downscoping and `invalid_target`. APIs are Confidential Clients with a Resource Identifier; Authora itself is `{Issuer}/api`. The Scopes of an Access Token are cut to its audience. Without `resource`, a token is meant for every Client that serves one of its Scopes, unless that API requires the parameter. |
| [RFC 9068](https://www.rfc-editor.org/rfc/rfc9068) JWT Profile for OAuth 2.0 Access Tokens | Opt-in per API: JWT Access Tokens (`typ: at+jwt`, `RS256`, signed with the ID Token keys) for tokens whose audience is exactly that API, with `iss`, `sub`, `aud`, `client_id`, `iat`, `exp`, `jti`, `scope` and, with a User, `auth_time`, `acr`, `amr`. Lifetime capped per API. All other tokens, and all tokens for Authora itself, stay opaque. With a User also `roles` (the User's API Roles of that API) and, for Grants with the Scope `groups`, `groups`, read when the token is issued. A DPoP-bound token has `cnf` with `jkt`. No identity claims; no encrypted tokens. |
| [RFC 9449](https://www.rfc-editor.org/rfc/rfc9449) DPoP | Sender-constrained Access Tokens for all grant types (`token_type: DPoP`, `cnf.jkt` in introspection and JWT Access Tokens); Refresh Tokens of Public Clients bound to the same key; `dpop_jkt` at the authorization endpoint and proofs at the pushed authorization request endpoint bind the Authorization Code. Proofs with `ES256`, `ES384`, `RS256` or `PS256` (`dpop_signing_alg_values_supported`), single use across instances (stored in the database), `iat` window configurable. Optional by default, required per Client. Server nonces (`DPoP-Nonce`) supported, off by default. UserInfo and the admin API accept the `DPoP` scheme and reject bound tokens sent as `Bearer`. The conformance suite tests DPoP only in its FAPI 2.0 plans, which are not run. |
| [RFC 9126](https://www.rfc-editor.org/rfc/rfc9126) Pushed Authorization Requests | `POST /oauth/par` with the same Client authentication as the token endpoint; single-use `request_uri` references (`urn:ietf:params:oauth:request_uri:…`), consumed with the authorization response. Optional by default, can be required per Client or for all Clients (`require_pushed_authorization_requests`). |
| [RFC 9207](https://www.rfc-editor.org/rfc/rfc9207) Authorization Server Issuer Identification | `iss` in every authorization response. |
| [RFC 8414](https://www.rfc-editor.org/rfc/rfc8414) / [OpenID Connect Discovery 1.0](https://openid.net/specs/openid-connect-discovery-1_0.html) | `/.well-known/openid-configuration` |
| [OpenID Connect Core 1.0](https://openid.net/specs/openid-connect-core-1_0.html) | Authorization Code flow, ID Tokens (`RS256`), UserInfo, `nonce`, `prompt`, `max_age`, `auth_time`, `at_hash`, `ui_locales` (English and German, `ui_locales_supported`), Scopes `openid`, `profile` (with `locale`), `email`, `groups`. |
| [OpenID Connect RP-Initiated Logout 1.0](https://openid.net/specs/openid-connect-rpinitiated-1_0.html) | `end_session_endpoint` with `id_token_hint` (also expired), `client_id`, `post_logout_redirect_uri`, `state` and `ui_locales`; Post-logout Redirect URIs registered per Client; confirmation page unless the hint belongs to the current Session. |
| [OpenID Connect Back-Channel Logout 1.0](https://openid.net/specs/openid-connect-backchannel-1_0.html) | `sid` in ID Tokens; signed Logout Tokens (`typ: logout+jwt`) with `sub` and `sid` to the Back-Channel Logout URI of every Client that received tokens in a Session that is ended explicitly, from a database outbox with retries. `backchannel_logout_session_supported`. |
| [RFC 7517](https://www.rfc-editor.org/rfc/rfc7517) JWK / [RFC 7638](https://www.rfc-editor.org/rfc/rfc7638) JWK Thumbprint | JWKS, `kid` as thumbprint. |
| [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) Problem Details | Errors of the admin API. |
| [RFC 6238](https://www.rfc-editor.org/rfc/rfc6238) TOTP / [RFC 4226](https://www.rfc-editor.org/rfc/rfc4226) HOTP | Authenticator apps as a second factor: HMAC-SHA-1, 6 digits, 30-second steps, one step of drift either way, 160-bit secrets; a used time step is rejected. Set up with an `otpauth://totp/` URI ([Key Uri Format](https://github.com/google/google-authenticator/wiki/Key-Uri-Format)) as QR code. No SHA-256/SHA-512, other lengths or periods, no HOTP counters. |
| [WebAuthn Level 2](https://www.w3.org/TR/webauthn-2/) | Passkeys as a second factor, or alone if the sign-in policy allows it (with [Fido2NetLib](https://github.com/passwordless-lib/fido2-net-lib)): relying party Id = host of the Issuer, only the Issuer's origin, user verification and discoverable credentials *preferred* (*required* for passkey sign-in), attestation `none` (no metadata service, every authenticator is accepted), algorithms ES256, ES384, ES512, RS256 – RS512, PS256 – PS512, EdDSA. Challenges are 32 random bytes, stored as hashes, single-use and valid for 5 minutes. A signature counter that does not increase is rejected (possible clone). The backup flags (BE, BS) of WebAuthn Level 3 decide between `hwk` and `swk`. Not supported: passwordless sign-in, conditional UI (autofill), attestation and authenticator allow lists, `largeBlob`, `prf` and other extensions. |
| [RFC 8176](https://www.rfc-editor.org/rfc/rfc8176) Authentication Method Reference Values | `amr` in ID Tokens: `pwd`, `fed` (signed in through an external identity provider), `otp` (authenticator app or recovery code), `hwk`/`swk` for passkeys, `mfa` for two or more factors, and Authora's own `email` for a code by email. |
| [OpenID Connect Core 1.0](https://openid.net/specs/openid-connect-core-1_0.html) as Relying Party | Sign-in through external OpenID Connect providers (generic, with a preset for Google): Authorization Code flow with `state`, `nonce` and PKCE `S256`; `client_secret_basic`, or `client_secret_post` if the provider only lists that, or the Client Id alone without a secret; ID Tokens signed with `RS256`, `ES256` or `PS256` by a key of the provider's JWKS, checked for `iss`, `aud`, `azp`, `exp` and `iat` (2 minutes of clock skew) and `nonce`. Discovery and keys are cached and reloaded once when an unknown key appears; the Issuer and every endpoint must use HTTPS, and each request (headers and body together) must finish within `Authora:ExternalSignIn:Timeout`, with discovery documents and key sets of at most 512 KB and token responses of at most 256 KB. An `iss` parameter in the response ([RFC 9207](https://www.rfc-editor.org/rfc/rfc9207)) must name the provider. The provider is the first factor: `acr` stays `urn:authora:acr:pwd`, and a User's second factor is still required. |
| [OpenID Connect Core 1.0](https://openid.net/specs/openid-connect-core-1_0.html) `acr` / [OpenID EAP ACR Values 1.0](https://openid.net/specs/openid-connect-eap-acr-values-1_0.html) | `acr` in ID Tokens with the levels `urn:authora:acr:pwd` and `urn:authora:acr:mfa`, and `phr` for passkeys; `acr_values` with step-up. |
| [RFC 9470](https://www.rfc-editor.org/rfc/rfc9470) Step-up Authentication Challenge | The admin API answers a token without a required second factor with `insufficient_user_authentication` and `acr_values`. `max_age` in the challenge is not used. |

## Conformance testing

Every pull request and every commit to `main` runs the [OpenID Foundation conformance suite](https://gitlab.com/openid/conformance-suite) (version `release-v5.3.4`) against the container built from it, with three certification test plans: **Basic OP** (`oidcc-basic-certification-test-plan`, discovery, static Clients), **RP-Initiated Logout OP** (`oidcc-rp-initiated-logout-certification-test-plan`, `response_type=code`, static Clients) and **Back-Channel Logout OP** (`oidcc-backchannel-rp-initiated-logout-certification-test-plan`, `response_type=code`, static Clients). The [Conformance workflow](https://github.com/DuttonAlan/Authora/actions/workflows/conformance.yml) fails if a result changes. See [Run the conformance tests](../how-to/run-the-conformance-tests.md).

All 35 test modules of the Basic OP plan run. None fails. Those that warn or are skipped are recorded, with reasons, in `tests/conformance/expected-failures.json` and `expected-skips.json`:

| Test | Result | Reason |
|---|---|---|
| `oidcc-scope-address`, `oidcc-scope-phone`, `oidcc-scope-all` | Skipped | The `address` and `phone` Scopes are not supported. |
| `oidcc-unsigned-request-object-supported-correctly-or-rejected-as-unsupported` | Skipped | Request objects are not supported; the `request` parameter is rejected with `request_not_supported`. |
| `oidcc-scope-profile` | Warning | Users have only a first and last name, so `profile` returns `name`, `given_name` and `family_name`. |
| `oidcc-scope-email`, `oidcc-alternate-happy-flow` | Warning | ID Tokens contain the claims of the approved Scopes, not only UserInfo. Allowed, but the suite points out the privacy risk. |
| `oidcc-userinfo-post-body` | Warning | UserInfo accepts the Access Token only in the `Authorization` header. |
| `oidcc-claims-essential` | Warning | The `claims` parameter is not supported. |

`oidcc-prompt-login`, `oidcc-max-age-1`, `oidcc-ensure-registered-redirect-uri` and `oidcc-ensure-request-object-with-redirect-uri` end with the result *Review*: they pass, and the suite's log contains the page Authora showed (sign-in or error page) for a person to check, as certification requires.

All 11 test modules of the RP-Initiated Logout OP plan run, without failures, warnings or skips. Eight of them end with *Review*, with the page Authora showed: the error page for an invalid, modified or foreign `id_token_hint`, a missing hint with a `post_logout_redirect_uri` and no `client_id`, or an unregistered `post_logout_redirect_uri`; the *You are signed out* page otherwise.

Both test modules of the Back-Channel Logout OP plan run, without failures, warnings or skips: the discovery document advertises back-channel logout with `sid`, and after an RP-initiated logout the suite receives a valid Logout Token whose `sub` and `sid` match the ID Token, and a later `prompt=none` request fails because the User is signed out.

The test Clients are Confidential Clients for which [PKCE is optional](oauth-endpoints.md#pkce), because the Basic OP plan sends PKCE in only one of its tests.

Passing the tests is not a certification: Authora has not been certified by the OpenID Foundation.

## Not supported

Authora deliberately keeps a small feature set. Not supported today:

**Users**

- Self-registration with a password. Administrators create or [invite](oauth-endpoints.md#invitations) Users, or Users sign up through an external identity provider that allows it; Users change their own password at `/account/password`, reset a forgotten one by email (see [Password reset](oauth-endpoints.md#password-reset)) and confirm their address with a link (see [Email verification](oauth-endpoints.md#email-verification)).
- Passwordless sign-in with a passkey: passkeys are a second factor after the password. Second factors other than an authenticator app (TOTP) with recovery codes and passkeys, e.g. SMS or email codes.
- Linking an account at an external identity provider by its Email alone (a *trust email* setting): an account with the verified Email of a User is only linked after a sign-in to that User with its existing methods. Just-in-time provisioning takes only the Email, the name and the default Groups; no other claims are mapped to Users, and Users are not updated from the provider on later sign-ins.
- Logging out at the identity provider: signing out of Authora does not end the Session at the provider (no upstream RP-initiated or back-channel logout), and a logout at the provider does not end the Authora Session.
- At identity providers: the UserInfo endpoint, `form_post` and other response modes, encrypted ID Tokens, `private_key_jwt` and mTLS Client authentication, and SAML or OAuth-only providers.

**Protocols**

- Grant types other than `authorization_code`, `refresh_token` and `client_credentials`, e.g. the device flow or token exchange.
- Session management and front-channel logout. The end-session endpoint ignores `logout_hint`.
- `claims_locales`, and languages other than English and German: the pages and emails are translated with resource files (`PageTexts.<language>.resx`, `EmailTexts.<language>.resx`), and a language needs both before it can be offered. Right-to-left languages, and translating the admin interface.
- Back-channel logout when a Session expires or stays unused: only Sessions that are ended explicitly (sign-out, password change or reset, removed second factor, an administrator) notify their Clients, which the specification allows. Clients see the expiry of their own tokens instead.
- Encrypted Logout Tokens, and `sub` without `sid` or vice versa: Logout Tokens are signed only and always carry both.
- JWT-secured authorization requests (JAR, RFC 9101) and request objects: the `request` parameter, and `request_uri` other than a reference of a pushed authorization request. Pushed requests are plain form parameters, not request objects.
- Response modes other than `query`, e.g. `form_post`.
- The `claims` parameter, the `address` and `phone` Scopes, and Access Tokens in the body of UserInfo requests.
- Dynamic Client registration.
- Pairwise subject identifiers.
- JWT Access Tokens for several audiences, for Authora itself, or for tokens requested without `resource`: these are always opaque and checked through introspection.
- Signing algorithms other than `RS256`.

**Access model**

- Authora's admin Roles and Permissions in tokens: they control access to Authora's own admin API only. Applications get [API Roles](admin-api.md#api-roles) (`roles`, only in tokens for their API) and released Groups (`groups`) instead. API Roles are flat: no hierarchy, no Permissions inside them, and no Roles of one API shared with another.
- Consent per Scope: the User allows or denies a request as a whole and cannot approve only some of its Scopes. Consents do not expire; they last until the User or an administrator revokes them.
