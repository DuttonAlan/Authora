# Configuration

Authora reads its settings from `appsettings.json`, `appsettings.{Environment}.json`, environment variables and command-line arguments, in this order; later sources win.

- **Environment variables** use `__` instead of `:`, e.g. `Authora__OAuth__Issuer`. List items get an index: `Authora__Oidc__AdditionalKeyPaths__0`.
- **Durations** use the format `[d.]hh:mm:ss`, e.g. `00:15:00` for 15 minutes or `90.00:00:00` for 90 days. A plain number is read as days (`15` is 15 days), and the upper limits make startup fail on that mistake.
- **Validation:** Authora checks every setting at startup and refuses to start with an invalid one, naming the setting.

## Required settings

| Setting | Description |
|---|---|
| `ConnectionStrings:Database` | PostgreSQL connection string, e.g. `Host=db;Database=authora;Username=authora_app;Password=…`. |
| `Authora:OAuth:Issuer` | The public URL of Authora, e.g. `https://auth.example.com`. HTTPS; HTTP only for loopback hosts in `Development`. No query, no fragment, no trailing `/`. All endpoint URLs and the `iss` claim are built from it. Use a dedicated host without a path: Authora serves its endpoints at the root, so a path prefix is not supported. Its host is the WebAuthn relying party Id: passkeys stop working when it changes. |
| `Authora:Oidc:SigningKeyPath` | PEM file with the RSA private key (at least 2048 bits, unencrypted) that signs ID Tokens. Relative paths are resolved against the content root. Not needed, and not allowed, with `Authora:Oidc:KeyManagement` set to `Automatic`. |
| `AllowedHosts` | Host names Authora answers to, separated by `;`, e.g. `auth.example.com`. Outside `Development`, it must be set and must not contain `*`. |

## OAuth

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:OAuth:AllowHttpResourceIdentifiers` | `false` | `false` outside `Development` | Whether the Resource Identifiers of APIs may use plain HTTP, e.g. `http://localhost:5000`. `appsettings.Development.json` sets it to `true` for local APIs. Authora does not start with `true` in any other environment. |
| `Authora:OAuth:AuthorizationCodeLifetime` | `00:01:00` | at most 10 minutes | Lifetime of Authorization Codes. |
| `Authora:OAuth:GrantLifetime` | `90.00:00:00` | at most 365 days | Absolute lifetime of a Grant, counted from the code exchange. No token of the Grant expires later, so rotating Refresh Tokens cannot keep it alive; afterwards the User has to approve the Client again. |
| `Authora:OAuth:CorsOriginsCacheDuration` | `00:01:00` | at most 1 hour | How long the allowed CORS origins (from the Redirect URIs of enabled Clients) are cached. `00:00:00` disables the cache. |
| `Authora:OAuth:RequirePushedAuthorizationRequests` | `false` | | Whether every Client must push its authorization requests to `POST /oauth/par` ([RFC 9126](https://www.rfc-editor.org/rfc/rfc9126)); a request to `/oauth/authorize` without `request_uri` is then rejected. Published as `require_pushed_authorization_requests` in the discovery document. Can also be required per Client, see [Pushed authorization requests](oauth-endpoints.md#pushed-authorization-requests). The admin interface always pushes its requests. |
| `Authora:OAuth:PushedAuthorizationRequestLifetime` | `00:01:00` | 1 second to 10 minutes | How long the `request_uri` of a pushed authorization request may wait for its first use (`expires_in`). From then on the User has 30 minutes to sign in and consent. |

Lifetimes of Access and Refresh Tokens are set per Client, in the admin interface or API: Access Tokens 3600 seconds by default (at most 1 day), Refresh Tokens 86400 seconds by default (at most 90 days, and always longer than the Access Token lifetime).

## DPoP

Sender-constrained tokens with DPoP ([RFC 9449](https://www.rfc-editor.org/rfc/rfc9449)), see [DPoP](oauth-endpoints.md#dpop). DPoP is always available; whether a Client must use it is set per Client (`requiresDpop`).

| Setting | Default | Limits | Meaning |
|---|---|---|---|
| `Authora:Dpop:ProofLifetime` | `00:01:00` | 1 second to 10 minutes | How far the `iat` of a proof may lie before or after the server's time. An accepted proof is remembered this long in `auth.dpop_proofs` to reject its reuse. |
| `Authora:Dpop:RequireNonce` | `false` | | Whether proofs must contain a server nonce (RFC 9449, Section 8). A proof without one is answered with `use_dpop_nonce` and a nonce in the `DPoP-Nonce` header. Nonces are protected with the Data Protection keys and accepted for 5 to 10 minutes, so all instances must share the keys, see [Data Protection](#data-protection). |

## OpenID Connect

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Oidc:KeyManagement` | `Files` | `Files` or `Automatic` | Where the signing keys come from: PEM files you create and replace (`Files`), or keys Authora generates, rotates and retires itself and keeps in the database, encrypted with the Data Protection keys (`Automatic`), see [Let Authora rotate keys](../how-to/rotate-signing-keys.md#let-authora-rotate-keys). With `Automatic`, `Authora:DataProtection:KeysPath` must be set outside `Development`. Changing it needs a restart. |
| `Authora:Oidc:SigningKeyPath` | – (required with `Files`) | not set with `Automatic` | See above. Startup fails if the file is missing, unreadable, encrypted, not RSA, shorter than 2048 bits or only a public key. |
| `Authora:Oidc:AdditionalKeyPaths` | `[]` | | PEM files with RSA keys that are only published in the JWKS, for key rotation. Public keys are enough. Also allowed with `Automatic`, to keep the last key file published after switching. |
| `Authora:Oidc:IdTokenLifetime` | `00:05:00` | at most 1 hour | Lifetime of ID Tokens. |
| `Authora:Oidc:KeyReloadInterval` | `00:01:00` | 10 seconds to 1 hour | How often the key files are checked for changes. With `Automatic`, how often every instance maintains the keys and reads them again from the database, so a new active key reaches every instance within one interval. Changing it needs a restart. |
| `Authora:Oidc:AutomaticKeys:RotationInterval` | `90.00:00:00` | 1 day to 365 days | With `Automatic`: how long a key signs before the next one takes over. |
| `Authora:Oidc:AutomaticKeys:PublishLead` | `2.00:00:00` | at least 2 hours, less than `RotationInterval` | With `Automatic`: how long a new key is published in the JWKS before it signs, so every Client that caches the JWKS (up to one hour) knows it in time. |
| `Authora:Oidc:AutomaticKeys:RetainFor` | `2.00:00:00` | at least 25 hours | With `Automatic`: how long a key stays published after it stopped signing: at least the longest lifetime of a signed token (JWT Access Tokens: up to 1 day) plus the hour Clients cache the JWKS. |
| `Authora:Oidc:AutomaticKeys:KeySize` | `3072` | `2048`, `3072` or `4096` | With `Automatic`: the size in bits of new RSA keys. Existing keys keep their size. |

## Back-channel logout

How Logout Tokens are sent to the Back-Channel Logout URIs of Clients, see [Back-channel logout](openid-connect.md#back-channel-logout).

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:BackchannelLogout:AllowHttp` | `false` | `false` outside `Development` | Whether Back-Channel Logout URIs may use plain HTTP. `appsettings.Development.json` sets it to `true` for local Clients. Authora does not start with `true` in any other environment, because a Logout Token identifies the User. Checked again before each delivery: with `false`, notifications to an HTTP URI saved earlier are given up without being sent. |
| `Authora:BackchannelLogout:AllowPrivateNetworks` | `false` | | Whether Logout Tokens may be sent to loopback, private (RFC 1918, unique local), shared (RFC 6598), link-local and other non-public addresses. Off, so whoever manages Clients cannot make Authora send requests into its own network, e.g. to a cloud metadata service. Checked when connecting, on the addresses the host name resolves to; with an outbound proxy, on the proxy's address. A refused delivery is retried like any other failure. `appsettings.Development.json` sets it to `true` for local Clients; set it to `true` if Clients run inside your network. |
| `Authora:BackchannelLogout:Timeout` | `00:00:05` | 1 to 30 seconds | How long a Client may take to answer before the delivery counts as failed. |
| `Authora:BackchannelLogout:MaxAttempts` | `10` | 1 to 50 | Attempts per notification before Authora gives up. Retries wait 10 seconds, then twice as long each time, at most one hour. |
| `Authora:BackchannelLogout:MaxAge` | `1.00:00:00` | 1 minute to 7 days | How long after the Session ended a notification is still sent; afterwards Authora gives up without sending it, even with attempts left. |
| `Authora:BackchannelLogout:PollInterval` | `00:00:05` | 1 second to 5 minutes | How often each instance looks for due notifications. Changing it needs a restart. |
| `Authora:BackchannelLogout:BatchSize` | `20` | 1 to 100 | Notifications an instance sends at the same time. An instance claims them for `Timeout` plus one minute; if it stops while sending, another instance sends them after that. |

## External identity providers

How Authora talks to external OpenID Connect providers. The providers themselves are managed through the [admin API](admin-api.md#identity-providers). A sign-in through a provider must arrive back within 10 minutes (fixed).

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:ExternalSignIn:AllowHttp` | `false` | `false` outside `Development` | Whether providers may be reached over plain HTTP (Issuer, endpoints, key set). Authora does not start with `true` in any other environment, because the token request carries the Client Secret and the responses identify the User. |
| `Authora:ExternalSignIn:AllowPrivateNetworks` | `false` | | Whether providers may be reached at loopback, private (RFC 1918, unique local), shared (RFC 6598), link-local and other non-public addresses. Off, so whoever manages identity providers cannot make Authora send requests into its own network, e.g. to a cloud metadata service. Checked when connecting, on the addresses the host name resolves to; with an outbound proxy, on the proxy's address. `appsettings.Development.json` sets it to `true` for local providers; set it to `true` for a provider inside your network. |
| `Authora:ExternalSignIn:Timeout` | `00:00:10` | 1 to 30 seconds | How long a request to a provider (discovery, key set, token) may take, including reading the whole response. Requests use the default proxy settings of the host and never follow redirects. |

## Sign-in and Sessions

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:SignIn:SessionIdleTimeout` | `02:00:00` | at most 24 hours | A Session ends after this time without use. Keep it longer than the Access Token lifetime of the admin interface's Client, or active administrators are asked for their password again. |
| `Authora:SignIn:SessionLifetime` | `12:00:00` | at most 7 days, not shorter than the idle timeout | A Session ends after this time regardless of use. |
| `Authora:SignIn:MaxFailedAttempts` | `5` | 1 to 100 | Failed sign-ins in a row that lock a User out. Counted separately for each browser in which the User signed in before, and together for all others, see [Sign-in](oauth-endpoints.md#sign-in). |
| `Authora:SignIn:LockoutDuration` | `00:15:00` | at most 1 hour | How long a User stays locked out. Kept short, because anyone who knows an Email can trigger a lockout. |
| `Authora:SignIn:PendingSignInLifetime` | `00:05:00` | greater than 0, at most 15 minutes | How long a User with a second factor has after the password to complete it, before signing in starts over. |
| `Authora:SignIn:RecentAuthenticationWindow` | `00:10:00` | greater than 0, at most 1 hour | How long after authenticating a User may make sensitive changes to their account, such as setting up or removing the authenticator app or generating recovery codes, before being asked to sign in again. |
| `Authora:SignIn:EmailCodeLifetime` | `00:10:00` | 1 to 15 minutes | How long a code sent by email to sign in works. It can be tried 5 times. |
| `Authora:SignIn:MaxEmailCodesPerHour` | `5` | 1 to 100 | Codes to sign in that a User gets by email per hour, counted separately for browsers in which they signed in before and for all others. |

Which ways to sign in are on is set in the admin interface, not here, see [Choose how Users sign in](../how-to/configure-sign-in.md).

## Multi-factor authentication

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Mfa:IssuerName` | `Authora` | 1 to 64 characters, no colon or control characters | The name authenticator apps show next to the User's Email, and the relying party name of passkeys, e.g. the name of your company. Changing it does not change the entries Users already added. |
| `Authora:Mfa:RequireForAdministrators` | `true` | – | Require multi-factor authentication for every User who holds a Permission of the admin API. Such a User without a second factor sets up an authenticator app right after the password; an authorization request with `authora.admin` steps up a Session without one; and the admin API rejects their Access Tokens unless they come from a sign-in with two factors, also tokens of other Clients (`403`, `insufficient_user_authentication`). Only `appsettings.Development.json` and the Docker Compose file for local evaluation turn it off. |

The algorithm is fixed to what every authenticator app supports: TOTP with HMAC-SHA-1, 6 digits, 30-second steps, one step of clock drift either way; 10 recovery codes per set. The secrets are encrypted with the Data Protection keys below. See [Require multi-factor authentication](../how-to/require-multi-factor-authentication.md).

## Rate limits

Per client IP address (for IPv6 per /64 network, because one connection usually has a whole one) and **per instance**: the counters are kept in memory, so with several instances behind a load balancer a client gets up to *number of instances × limit* requests per minute. Limit at the load balancer or reverse proxy for a global limit, see [Run several instances](../how-to/run-several-instances.md#_3-set-the-rate-limits-at-the-proxy). Behind a reverse proxy, configure `Authora:ForwardedHeaders`, or all clients share one limit.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:RateLimiting:SignInPermitsPerMinute` | `10` | 1 to 100000 | Sign-in attempts, second factors at `/account/second-factor`, password changes at `/account/password`, Email changes at `/account/email` and the submissions of `/account/security/authenticator`, `/account/security/authenticator/remove` and `/account/security/recovery-codes` per minute, together. The same number, counted separately, limits every request (also `GET`) to `/account/external/…`, `/account/security/external-accounts/link/…` and `/account/security/external-accounts/complete`, which call the identity provider or record failures. |
| `Authora:RateLimiting:TokenPermitsPerMinute` | `300` | 1 to 100000 | Requests to `/oauth/token`, `/oauth/par`, `/oauth/revoke`, `/admin/signin`, `/admin/callback` and `/admin/session/refresh` per minute, together. |
| `Authora:RateLimiting:IntrospectionPermitsPerMinute` | `6000` | 1 to 100000 | Requests to `/oauth/introspect` per minute. Counted separately, so a busy API cannot block the sign-ins of an application on the same server. |
| `Authora:RateLimiting:PasswordResetPermitsPerMinute` | `5` | 1 to 100000 | Submissions of `/account/forgot-password`, `/account/reset-password`, `/account/invitation` and `/account/verify-email` per minute, together. Opening the pages is not limited. Each address also gets at most `Authora:PasswordReset:MaxEmailsPerHour` links. |
| `Authora:RateLimiting:EmailVerificationPermitsPerMinute` | `5` | 1 to 100000 | Requests for a new email verification link at `/account/email-verification` per minute. Opening the page is not limited. Each User also gets at most `Authora:EmailVerification:MaxEmailsPerHour` links. |
| `Authora:RateLimiting:RegistrationPermitsPerMinute` | `5` | 1 to 100000 | Submissions of `/account/register` and `/account/register/confirm` per minute, together. Opening the pages is not limited. Each address also gets at most `Authora:Registration:MaxEmailsPerHour` registration emails. |
| `Authora:RateLimiting:AuditExportPermitsPerMinute` | `10` | 1 to 100000 | Requests to `GET /api/audit-events/export` per minute. Each export reads every event of its range, so the limit is low. |

Requests over the limit get `429 Too Many Requests`.

## Reverse proxy

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:ForwardedHeaders:KnownProxies` | `[]` | valid IP addresses | Proxies whose `X-Forwarded-For` and `X-Forwarded-Proto` headers are trusted. |
| `Authora:ForwardedHeaders:KnownNetworks` | `[]` | CIDR, at most `/8` (IPv4) or `/7` (IPv6) broad, not containing `::ffff:0:0/96` | Networks whose forwarded headers are trusted. |
| `Authora:ForwardedHeaders:ForwardLimit` | `1` | 1 to 10 | Number of proxies in front of Authora. |

The forwarded headers are only read when one of the lists is set. See [Configure a reverse proxy](../how-to/configure-a-reverse-proxy.md).

## Data Protection

| Setting | Default | Description |
|---|---|---|
| `Authora:DataProtection:KeysPath` | not set | Directory for the keys that encrypt antiforgery tokens, admin interface cookies, the cookie of a sign-in through an external identity provider, the secrets of authenticator apps, the Client Secrets of identity providers, the DPoP server nonces and, with `Authora:Oidc:KeyManagement` set to `Automatic`, the private signing keys, shared by all instances. **Back it up**: without the keys, no authenticator app works any more, every identity provider needs its Client Secret set again, and automatic signing keys are replaced by a new key that every Client has to fetch from the JWKS. Required outside `Development` with automatic signing keys. Without it, keys are kept in the home directory of the user that runs Authora, or only in memory, and outside `Development` Authora logs the warning 24001 at startup, because several instances cannot share them. The container image sets `/var/lib/authora/keys`. |
| `Authora:DataProtection:CertificatePath` | not set | PKCS#12 file (`.pfx`) with a certificate and its private key that encrypts the keys at rest. Requires `KeysPath`. |
| `Authora:DataProtection:CertificatePassword` | not set | Password of the certificate file. |

See [Persist Data Protection keys](../how-to/persist-data-protection-keys.md).

## Email

Authora sends email through an SMTP server, for links with one-time tokens such as password resets and address verification. Without `Authora:Email:Host`, email delivery is off, and so are the features that send email; Authora logs event 14002 at startup. Once the host is set, the other settings are checked at startup.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Email:Host` | not set | host name or IP address, without scheme or port | The SMTP server, e.g. `smtp.example.com`. Setting it turns email delivery on. |
| `Authora:Email:Port` | by `TlsMode`: `587`, `465` or `25` | 1 to 65535 | Port of the SMTP server. |
| `Authora:Email:TlsMode` | `StartTls` | `StartTls`, `Implicit`, `None` | `StartTls` connects in plain text and requires the server to upgrade with STARTTLS (submission, port 587). `Implicit` uses TLS from the start (port 465). `None` sends links and credentials unencrypted and is refused outside `Development`. |
| `Authora:Email:Username` | not set | set together with `Password` | User name for SMTP authentication. Without it, Authora sends without authentication. |
| `Authora:Email:Password` | not set | set together with `Username` | Password for SMTP authentication. Keep it in a secret store. |
| `Authora:Email:SenderAddress` | not set | required when `Host` is set; one address without display name | The `From` address, e.g. `no-reply@example.com`. Also gives the domain of the `Message-ID`. |
| `Authora:Email:SenderName` | `Authora` | 1 to 100 characters, no line breaks | The display name of the sender. |
| `Authora:Email:Timeout` | `00:00:30` | 1 second to 5 minutes | How long connecting, signing in and sending may take per email. |
| `Authora:Email:TrustedCertificatePath` | not set | PEM or DER certificate file; requires `StartTls` or `Implicit` | A certificate trusted as the only root for the SMTP server's certificate, e.g. a private CA or a self-signed certificate. Without it, the system's trusted CAs apply. Either way, the host name is checked, and the server's certificate must be valid for server authentication (an Extended Key Usage that allows only e.g. client authentication is rejected). Relative paths are resolved against the content root. Startup fails if the file cannot be loaded. |

The certificate of the SMTP server is always validated; there is no setting to turn that off. Every email has a plain-text and an HTML version.

## Languages

The sign-in, consent, sign-out and account pages and the emails are shown in English or German. A page takes the first offered language of: the `ui_locales` of the authorization or logout request, the language the signed-in User chose at `/account`, the browser's `Accept-Language`, and `DefaultLanguage`. An email takes the recipient's chosen language, for a registration the language of the registration page, otherwise `DefaultLanguage` (see [Customize the emails](../how-to/customize-the-emails.md#languages)). The admin interface and the APIs stay English.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Localization:Languages` | empty: `en`, `de` | `en`, `de`, each once | The offered languages, published as `ui_locales_supported`. A language Authora has no translation for is refused at startup. |
| `Authora:Localization:DefaultLanguage` | `en` | one of the offered languages | The language when nothing asks for an offered one. Changed email texts of this language are also used for emails in a language whose texts were not changed. |

## Invitations

New Users created without a password get a link to `{Issuer}/account/invitation`, where they choose it (see [Invitations](oauth-endpoints.md#invitations)). Needs email delivery (`Authora:Email:Host`); without it, administrators enter an initial password.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Invitations:LinkLifetime` | `7.00:00:00` | 1 hour to 30 days | How long an invitation works. A newer one of the same User replaces an older one right away. |

## Password reset

Users who forgot their password ask for a reset link on the sign-in page, and administrators can send one from the admin API. Both need email delivery (`Authora:Email:Host`). The link points to `{Issuer}/account/reset-password` and works once.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:PasswordReset:SelfServiceEnabled` | `true` | | Whether the sign-in page offers "Forgot password?". With `false`, `/account/forgot-password` returns `404`; links sent by an administrator still work. |
| `Authora:PasswordReset:LinkLifetime` | `00:30:00` | 1 minute to 24 hours | How long a reset link works. A newer link of the same User replaces an older one right away. |
| `Authora:PasswordReset:MaxEmailsPerHour` | `3` | 1 to 100 | Reset links the sign-in page sends to one address per hour. Further requests get the same answer but send nothing, so a mailbox cannot be flooded. Links sent by an administrator are not limited but count towards it. The limit is per address, so anyone who knows the address can use it up and delay the User's own reset by up to an hour; an administrator can still send a link. |

## Registration

Whether people can create their own account is decided in the admin interface (Security › Registration) or with `PUT /api/registration-policy`, not here (see [Allow self-registration](../how-to/allow-self-registration.md)). Registration needs email delivery (`Authora:Email:Host`): the account is only created once the person opens the link sent to `{Issuer}/account/register/confirm`.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Registration:LinkLifetime` | `1.00:00:00` | 15 minutes to 7 days | How long the link to confirm a registration works. An expired registration is deleted by the cleanup. |
| `Authora:Registration:MaxEmailsPerHour` | `3` | 1 to 100 | Registration emails one address gets per hour: links and notices that an account exists, together. Further registrations get the same answer on the page but send nothing, so a mailbox cannot be flooded. |

## Email verification

Users confirm their Email with a link to `{Issuer}/account/verify-email`, which sets `email_verified` to `true` (see [Email verification](oauth-endpoints.md#email-verification)). Sending links needs email delivery (`Authora:Email:Host`); without it, administrators can only mark addresses as verified.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:EmailVerification:SendAutomatically` | `true` | | Whether a link is sent in the background when a User is created with a password or their Email changes to a different address. With `false`, administrators send links with `POST /api/users/{id}/email-verification`. |
| `Authora:EmailVerification:LinkLifetime` | `1.00:00:00` | 1 minute to 24 hours | How long a verification link works. A newer link of the same User replaces an older one right away. |
| `Authora:EmailVerification:MaxEmailsPerHour` | `3` | 1 to 100 | How many links a signed-in User can request for themselves at `/account/email-verification` or by changing their Email at `/account/email` per hour. Links sent automatically or by an administrator in that hour count too, but are never held back. |

## Bootstrap

Used when Authora starts. Nothing is created a second time.

| Setting | Default | Description |
|---|---|---|
| `Authora:Bootstrap:Administrator:Email` | not set | Email of the first administrator. If no administrator who can sign in exists and this is set, Authora creates one with the `admin` Role. |
| `Authora:Bootstrap:Administrator:Password` | not set | Initial password, 12 to 128 characters and not a common one. Required while the administrator still has to be created. Remove it afterwards; Authora logs event 7007 while it is set. |
| `Authora:Bootstrap:Administrator:FirstName` | `Authora` | |
| `Authora:Bootstrap:Administrator:LastName` | `Administrator` | |
| `Authora:Bootstrap:Client:Name` | `Authora Admin` | Name of an optional Public Client for the admin API. |
| `Authora:Bootstrap:Client:RedirectUris` | `[]` | If set, Authora creates that Client, allowed the Scope `authora.admin`, as long as no enabled Client other than the admin interface's own is allowed `authora.admin`. Useful for scripts, see [Call the admin API](../how-to/call-the-admin-api.md). |

## Admin interface

| Setting | Default | Description |
|---|---|---|
| `Authora:AdminUi:Enabled` | `true` | When `false`, `/admin/*` answers `404` and its Client is not created. An existing Client is kept. |

## Cleanup

A background service deletes expired data.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Cleanup:Interval` | `01:00:00` | 1 minute to 1 day | How often the cleanup runs. The first run is one interval after startup. |
| `Authora:Cleanup:Retention` | `7.00:00:00` | at least 1 day | How long Authorization Codes, Grants, tokens, Sessions and the one-time tokens of email links are kept after they expired or were revoked. Pending sign-ins, passkey challenges, pushed authorization requests and the records of used DPoP proofs are deleted as soon as they expired (or, for pushed requests, were used). Reuse of a consumed code or Refresh Token is only detected while its row exists. Grants approved in a Session that is not revoked are kept until it is, so its Clients can still be notified (back-channel logout). |
| `Authora:Cleanup:BatchSize` | `1000` | 1 to 10000 | Rows deleted per statement. |
| `Authora:Cleanup:AuditRetention` | `365.00:00:00` | at least 30 days | How long audit events are kept. |

## Audit log

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Audit:SealInterval` | `00:00:05` | 1 second to 5 minutes | How often new audit events are sealed into the hash chain. |
| `Authora:Audit:BatchSize` | `1000` | 1 to 10000 | Events sealed or verified per batch. |

## Webhooks

Settings of the webhooks that send audit events to your systems, see [Stream audit events](../how-to/stream-audit-events.md). A webhook is configured in the admin interface or the admin API, not here.

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Webhooks:AllowHttp` | `false` | | Allows `http://` endpoints. For development only: outside `Development`, Authora refuses to start with it on. |
| `Authora:Webhooks:AllowPrivateNetworks` | `false` | | Allows endpoints in loopback, private, link-local and other non-public addresses, e.g. a SIEM in your own network. Off, such addresses are refused when a webhook is created and when they are called. |
| `Authora:Webhooks:Timeout` | `00:00:05` | 1 to 30 seconds | How long one delivery may take. A slower endpoint counts as failed. |
| `Authora:Webhooks:MaxAttempts` | `10` | 1 to 50 | Attempts per delivery before it is given up. |
| `Authora:Webhooks:MaxAge` | `1.00:00:00` | 1 minute to 7 days | An event is attempted only within this time after it was recorded; afterwards it is given up, even with attempts left. |
| `Authora:Webhooks:PollInterval` | `00:00:05` | 1 second to 5 minutes | How often each instance queues the new events and sends the due deliveries. |
| `Authora:Webhooks:BatchSize` | `20` | 1 to 100 | Events or deliveries handled per batch. |
| `Authora:Webhooks:MaxConsecutiveFailures` | `50` | 1 to 1000 | Deliveries given up in a row before the webhook is disabled. A delivery that succeeds starts the count again. |

The retry delays start at 10 seconds, double with every failure and are capped at one hour. A delivery holds its claim for the timeout plus one minute, so another instance takes it over if the first one stops.

## Metrics and traces

| Setting | Default | Limits | Description |
|---|---|---|---|
| `Authora:Telemetry:Enabled` | `false` | | Turns on the OpenTelemetry SDK and the OTLP exporter. Off, nothing is sent anywhere. |
| `Authora:Telemetry:Metrics` | `true` | | Export metrics, when enabled. |
| `Authora:Telemetry:Traces` | `true` | | Export traces, when enabled. |
| `Authora:Telemetry:Logs` | `false` | | Export logs through OTLP too, with trace and span Ids, when enabled. The console logging stays as it is. |
| `Authora:Telemetry:TraceSampleRatio` | `1.0` | 0 to 1 | Share of the traces that start in Authora which are recorded. A span with a trusted parent follows its parent's decision. |
| `Authora:Telemetry:TrustIncomingTraceContext` | `false` | | Continue the trace of an incoming `traceparent` header. Off, every request starts a new trace, so outside callers cannot choose trace Ids or force sampling. Also applies while `Enabled` is off, e.g. to the `TraceId` of log scopes. |

Where and how the data is sent is configured with the standard environment variables of OpenTelemetry, which the SDK reads itself; Authora has no copies of them:

| Variable | Default | Use |
|---|---|---|
| `OTEL_EXPORTER_OTLP_ENDPOINT` | `http://localhost:4317` | The OTLP receiver, usually an OpenTelemetry Collector. |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | `grpc` | `grpc` or `http/protobuf`. With `http/protobuf`, the paths `/v1/metrics`, `/v1/traces` and `/v1/logs` are added to the endpoint. |
| `OTEL_EXPORTER_OTLP_HEADERS` | | Headers of the export requests, e.g. `Authorization=Bearer …` for a hosted backend. |
| `OTEL_SERVICE_NAME` | `authora` | The service name. |
| `OTEL_RESOURCE_ATTRIBUTES` | | Further resource attributes, e.g. `deployment.environment.name=production`. `service.instance.id` is a new random Id per process unless set here. |

The per-signal variants (`OTEL_EXPORTER_OTLP_TRACES_ENDPOINT` etc.) and the batch and interval variables (`OTEL_METRIC_EXPORT_INTERVAL`, `OTEL_BSP_*`) work too. See [Monitor Authora](../how-to/monitor-authora.md) and [Metrics and traces](telemetry.md).

## ASP.NET Core settings

Standard ASP.NET Core settings work as usual, for example:

| Setting | Use |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` (default), `Development`. Only `Development` serves Swagger UI and relaxes the production checks. |
| `ASPNETCORE_URLS`, `ASPNETCORE_HTTP_PORTS` | Where Kestrel listens. The container image listens on HTTP port 8080. |
| `Kestrel:Certificates:Default:Path`, `…:KeyPath`, `…:Password` | TLS certificate when Kestrel terminates TLS. |
| `Logging:LogLevel:*` | Log levels. |
