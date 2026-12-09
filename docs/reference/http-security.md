# HTTP security headers and cookies

## Headers

| Header | Where | Purpose |
|---|---|---|
| `X-Content-Type-Options: nosniff` | All responses | Browsers do not run JSON as a script or page. |
| `X-Frame-Options: DENY`, CSP `frame-ancestors 'none'` | All responses | No clickjacking. |
| `Referrer-Policy: no-referrer` | All responses | Codes and Ids in URLs do not leak to other sites. |
| `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'; base-uri 'none'` | API responses | A response can never run as a page. |
| CSP `default-src 'none'; style-src 'self'; img-src 'self'; frame-ancestors 'none'; base-uri 'none'`, `Cache-Control: no-store` | Sign-in, sign-out, consent and account pages | Only Authora's own styles and no scripts; pages with a Session or a pending authorization are not cached. |
| CSP `default-src 'none'; script-src 'self'; connect-src 'self'; style-src 'self'; img-src 'self'; frame-ancestors 'none'; base-uri 'none'`, `Cache-Control: no-store` | Pages that use passkeys: `/account/second-factor`, `/account/security/passkeys` and, while passkey sign-in is on, `/account/login` | The WebAuthn calls run in the static module `/js/passkeys.js`, which fetches the options from the page itself; no inline or foreign scripts. |
| CSP `default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'` | Admin interface | No inline or foreign scripts and styles. |
| `Cross-Origin-Opener-Policy: same-origin` | Admin interface | Other windows cannot reach it through `window.opener`. |
| `Cache-Control: no-store` | Token, revocation, introspection and UserInfo responses; admin session endpoints | Tokens are never cached. |
| `Cache-Control: no-cache` | Admin interface files | Browsers load the new version after an update. |
| `Cache-Control: public, max-age=31536000, immutable` or `no-cache`, `ETag` | `/branding.css`, `/branding/logo`, `/branding/background`, `/clients/{id}/logo` | The stylesheet and images of the Branding and the logos of Clients. The pages link them with their version (`?v=…`), which is cached for good; without it, or with an old version, browsers check the `ETag`. The Branding reaches the pages as a stylesheet of their own origin, because their CSP allows no inline styles, and the images are served by Authora, because it allows no images from other sites. Links that administrators set for the pages (footer, application links) must be HTTPS or, for help, `mailto:`, so none can run a script. |
| `Strict-Transport-Security: max-age=31536000` | All responses outside `Development`, except for `localhost` | Browsers only use HTTPS. |

Plain HTTP requests are redirected to HTTPS when Kestrel knows the HTTPS port.

## Cookies

All cookies use the `__Host-` prefix: they are `Secure`, have the path `/` and no `Domain`, so subdomains cannot set or read them.

| Cookie | Attributes | Content |
|---|---|---|
| `__Host-authora_session` | `HttpOnly`, `SameSite=Lax`, no expiry | The Session token. The server enforces the idle timeout and the lifetime. |
| `__Host-authora_pending_sign_in` | `HttpOnly`, `SameSite=Strict`, 5 minutes (`Authora:SignIn:PendingSignInLifetime`) | The token of a pending sign-in between the password and the second factor, or of a step-up. Not a Session: the browser is not signed in with it. |
| `__Host-authora_device` | `HttpOnly`, `SameSite=Lax`, 180 days after the last sign-in | A random token that marks the browser as one the User signed in with before, so others cannot lock the User out of it. Stored only as a hash. Not a Session. |
| `__Host-authora_email_code` | `HttpOnly`, `SameSite=Strict`, `Authora:SignIn:EmailCodeLifetime` (10 minutes) | Binds a code sent by email to the browser that asked for it. Stored only as a hash. Not a Session. |
| `__Host-authora_external_sign_in` | `HttpOnly`, `SameSite=Lax`, 10 minutes | `state`, `nonce`, PKCE verifier, provider and return URL of a running sign-in or link through an external identity provider, encrypted. Deleted when the response of the provider arrives. |
| `__Host-authora_external_link` | `HttpOnly`, `SameSite=Lax`, 15 minutes | An account at an external identity provider with the verified Email of a User, waiting until the browser signs in to that User to link it: provider, `sub`, Email, User and return URL, encrypted. Deleted once the link is completed or refused. |
| `__Host-authora_antiforgery` | `HttpOnly`, `SameSite=Strict` | Antiforgery token of the sign-in, sign-out and consent forms. |
| `__Host-authora_admin` | `HttpOnly`, `SameSite=Strict`, no expiry | The admin interface's Access and Refresh Token, encrypted with Data Protection. |
| `__Host-authora_admin_signin` | `HttpOnly`, `SameSite=Lax`, 10 minutes | `state` and PKCE verifier of a running admin sign-in, encrypted. |

Because the cookies are `Secure` and the antiforgery system refuses to issue its cookie over plain HTTP, the sign-in only works over HTTPS.

## CORS

| Endpoint | Allowed origins | Methods | Headers | Exposed response headers |
|---|---|---|---|---|
| `/.well-known/openid-configuration`, `/.well-known/jwks.json` | Any | `GET` | – | – |
| `/oauth/token`, `/oauth/par`, `/oauth/revoke` | Origins of the Redirect URIs of enabled Clients | `POST` | `Content-Type`, `DPoP` | `DPoP-Nonce` |
| `/oauth/userinfo` | Origins of the Redirect URIs of enabled Clients | `GET`, `POST` | `Authorization`, `DPoP` | `DPoP-Nonce`, `WWW-Authenticate` |
| everything else, including `/oauth/introspect`, `/oauth/authorize`, `/account/*`, `/api/*` | none | | | |

No endpoint allows credentials (cookies) in cross-origin requests. The `DPoP` request header and the `DPoP-Nonce` response header let browser applications use DPoP ([RFC 9449](https://www.rfc-editor.org/rfc/rfc9449)), see [Bind tokens with DPoP](../how-to/bind-tokens-with-dpop.md).
