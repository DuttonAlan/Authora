# The admin interface

The admin interface at `/admin/` lets administrators manage Users, Groups, Roles, Clients and Scopes and read the audit log in the browser. This page explains how it signs in and why it is built the way it is.

## An application like any other

The admin interface has no special access. It is registered as a Client, `Authora Admin UI`, which Authora creates at startup, and it signs in through the same Authorization Code flow with PKCE (and a pushed authorization request) as every other application. The admin API then checks its Access Token exactly like any other Client's.

This means the admin API has a single way in. There is no separate admin login and no session-based shortcut that would need its own protection.

## Tokens never reach the browser

Single-page applications often keep their tokens in JavaScript. Then any script that runs on the page, e.g. through a cross-site scripting bug or a compromised dependency, can read the tokens and use them from anywhere, long after the page is closed.

The admin interface avoids this with a small **backend for frontend** inside Authora:

```mermaid
sequenceDiagram
    accTitle: Admin interface sign-in with a backend for frontend
    accDescr: The browser calls the API without a cookie and gets 401, then goes to the admin sign-in. Authora runs the Authorization Code flow on the server, keeps the tokens in an encrypted HttpOnly cookie, and turns that cookie into a Bearer token for each API request.
    participant B as Browser (admin interface)
    participant A as Authora
    B->>A: GET /api/me (X-Authora-Admin: 1)
    A-->>B: 401, no cookie yet
    B->>A: GET /admin/signin
    Note over A: Pushes the authorization request to itself (RFC 9126)
    A-->>B: Redirect to /oauth/authorize?client_id=…&request_uri=… (state and PKCE kept on the server)
    Note over B,A: Sign-in page if needed, no consent screen (first-party)
    A-->>B: Redirect to /admin/callback?code=…
    Note over A: Checks state and iss, exchanges the code on the server
    A-->>B: Cookie __Host-authora_admin (tokens, encrypted, HttpOnly)
    B->>A: /api/… with the cookie and X-Authora-Admin: 1
    Note over A: The cookie becomes "Authorization: Bearer …"
```

- The server runs the flow, keeps `state` and the PKCE verifier, and exchanges the code itself. It pushes the authorization request ([pushed authorization requests](../reference/oauth-endpoints.md#pushed-authorization-requests)), so the browser only carries a reference, and signing in works when Authora requires pushed requests for all Clients.
- The tokens live only in an encrypted, `HttpOnly` cookie. JavaScript cannot read it.
- For each `/api/*` request, Authora turns the cookie into a Bearer token before authentication, so the admin API code is unchanged.
- The tokens are Bearer tokens, not [DPoP-bound](tokens-and-sessions.md#bearer-and-dpop-bound-tokens): they never leave the server, so there is nothing in the browser a key would protect. Do not require DPoP for the `Authora Admin UI` Client.

A malicious script could still act as the administrator while the page is open, but it cannot take the tokens away. The strict Content Security Policy is what keeps such scripts out in the first place.

## Protection against cross-site requests

A cookie that grants API access invites cross-site request forgery. The admin API therefore accepts the cookie only with the header `X-Authora-Admin: 1`. Browsers cannot send a custom header to another origin without a CORS preflight, and `/api/*` never allows one. The cookie is also `SameSite=Strict`, and requests whose `Sec-Fetch-Site` header says they come from another site are ignored.

## Bound to the Session

The admin interface's tokens are tied to the Authora Session the administrator signed in with. A refresh only works while that Session is valid; otherwise Authora revokes the admin interface's Grant and the administrator signs in again.

When multi-factor authentication is required for administrators (`Authora:Mfa:RequireForAdministrators`), the API answers a token from a password-only sign-in with `403` and `insufficient_user_authentication`. The interface treats that like a `401` and signs in again; the authorization request asks for `authora.admin`, so Authora steps up the Session first, or has the administrator set up an authenticator app or a passkey.

This does not cut off access at once in every case:

- If the Session expires (idle timeout or absolute lifetime) or the administrator signs out of Authora in another tab, the Access Token already in the cookie stays usable until it expires (1 hour by default). Only the next refresh fails.
- If the User is signed out everywhere, deactivated or deleted, or gets a new password, their tokens are invalid immediately, because every token check compares the User's security stamp.

To remove an administrator's access right away, use **Sign out everywhere** or **Deactivate**, not a Session timeout.

## Refreshing safely across tabs

All tabs share one cookie, and a Refresh Token used twice revokes the whole Grant. The interface therefore refreshes in one tab at a time (using the Web Locks API), and the server skips a refresh if another tab did one in the last ten seconds.

## Why no consent screen

The admin interface is a *first-party* Client, so administrators are never asked for consent. See [Security model](security-model.md#first-party-clients) for why that is safe and what protects it.

## Hiding what you may not do

`GET /api/me` returns the User's Permissions, and the interface hides buttons for actions the User may not perform. This is only for convenience. The API checks every Permission on every request, whatever the interface shows.

Some values the interface can only write, never read: the Client Secrets of identity providers go to the API in a password field and come back only as "Set" or "None", and new Client Secrets of Authora's own Clients are shown once.

## The overview

The start page shows how Authora is used: sign-ins, failed sign-ins, tokens issued to Clients for themselves (`client_credentials`; tokens for Users are not recorded in the audit log) and new Users over the last 7, 14 or 30 days, each compared with the period before, a chart of sign-ins per day and the areas of the audit log with the most events. It reads them from the audit log (`GET /api/audit-events/activity`, see [Audit events](../reference/audit-events.md#activity)), which counts hours from the local midnight the browser sends, so the browser can add them up into the days of the administrator's time zone, also at offsets such as +05:30. Without `audit.read` the page shows only the size of the directory.

The charts are HTML and CSS, without a chart library. Each has a table view, and the stacked chart can be read with the arrow keys, so no value is reachable only by hovering. Their two colors are their own (`--chart-*` in `admin.css`), checked for color blindness against the light and the dark surface, so a custom accent color cannot make succeeded and failed hard to tell apart.

## No build step

The interface is plain HTML, CSS and JavaScript modules in `src/Authora.AdminUi/wwwroot`, with no framework and no build step. That project only packages them: Authora.Api serves them under `/admin/` and holds the backend (`AdminUiController`, `Api/AdminUi`). A publish copies them to `wwwroot/admin` of the API; run from the build output, e.g. with `dotnet run` or in the tests, they are read from the project (`UseStaticWebAssets` in `Program.cs`). All content is inserted as text, never as HTML, so names from the API cannot inject markup. The small code base and the absence of third-party scripts keep the attack surface small.

The accent color comes from the Branding (Settings › Appearance, see [Customize the sign-in pages](../how-to/customize-the-sign-in-pages.md)): `index.html` loads the generated `/branding.css` after `admin.css`. The Content Security Policy forbids style attributes, so the live preview of the Appearance page sets its colors as CSS custom properties through the CSS object model, which the policy allows. The design and the background pattern of the Branding reach the static page the same way: `/branding.css` sets the custom properties `--authora-design` and `--authora-pattern`, and `js/design.js`, a classic script in `<head>` that runs once the stylesheets above it have loaded, reads them and sets `<html data-design="box">` (the rules of `admin-box.css`) and `<html data-pattern="grid">` before the first paint.

## Turning it off

Set `Authora:AdminUi:Enabled` to `false` to serve `404` for `/admin/*`. The admin API keeps working for other Clients allowed `authora.admin`.
