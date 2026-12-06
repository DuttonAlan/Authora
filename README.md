<div align="center">

<img src="docs/public/logo.svg" alt="Authora logo" width="96" height="96">

# Authora

**Sign-in for your apps, on your own server.**

A lightweight, self-hosted OAuth 2.1 and OpenID Connect provider for small projects.<br>
One container, one PostgreSQL database, no per-user pricing.

[![Build](https://github.com/DuttonAlan/Authora/actions/workflows/build.yml/badge.svg)](https://github.com/DuttonAlan/Authora/actions/workflows/build.yml)
[![CodeQL](https://github.com/DuttonAlan/Authora/actions/workflows/codeql.yml/badge.svg)](https://github.com/DuttonAlan/Authora/actions/workflows/codeql.yml)
[![OpenID conformance](https://github.com/DuttonAlan/Authora/actions/workflows/conformance.yml/badge.svg)](docs/reference/standards.md#conformance-testing)
[![Latest release](https://img.shields.io/github/v/release/DuttonAlan/Authora?sort=semver)](https://github.com/DuttonAlan/Authora/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE.txt)
<br>
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![Docker](https://img.shields.io/badge/ghcr.io-authora-2496ED?logo=docker&logoColor=white)](https://github.com/DuttonAlan/Authora/pkgs/container/authora)

[**Website**](https://authora.alandutton.de/) ·
[**Get started**](docs/tutorials/getting-started.md) ·
[**Documentation**](docs/README.md) ·
[**Changelog**](CHANGELOG.md) ·
[**Report a bug**](https://github.com/DuttonAlan/Authora/issues/new/choose)

</div>

---

## Why Authora?

Every app needs sign-in, and nobody wants to build it twice. The big identity servers can do everything, and you pay for that in setup time, memory and moving parts. Hosted services are easy until the bill grows with your users, or your users' data has to stay on your own hardware.

Authora sits in between. Your applications send people to Authora to sign in and get back **standard tokens**, so any OpenID Connect library works with it: ASP.NET Core, `oidc-client-ts`, Spring, Django, you name it. You get two-step verification, passkeys, sign-in with Google, an admin interface and an audit log without writing a line of auth code.

```mermaid
sequenceDiagram
    autonumber
    actor User
    participant App as Your app
    participant Authora
    User->>App: Open the app
    App->>Authora: Redirect to sign-in (Authorization Code + PKCE)
    User->>Authora: Password, then TOTP or passkey
    Authora->>App: Authorization Code
    App->>Authora: Exchange code for tokens
    Authora-->>App: ID Token, Access Token, Refresh Token
    App-->>User: You're in
```

## Features

**For developers**

- **OAuth 2.1 and OpenID Connect**: Authorization Code with PKCE required by default, Client Credentials, ID Tokens, UserInfo, discovery and JWKS
- **Rotating Refresh Tokens** with reuse detection: a stolen token is caught on its second use
- **Tokens for your APIs**: audience-restricted Access Tokens, opaque by default and revoked instantly, JWT per API if you want them, plus introspection and revocation
- **Sender-constrained tokens** with DPoP, and pushed authorization requests
- **Sign-out that reaches your apps**: RP-initiated and back-channel logout

**For administrators**

- **Admin interface** at `/admin` that never hands a token to the browser
- **Users, Groups and Roles** with fine-grained Permissions, plus API Roles and Groups as claims for your applications
- **Two-step verification** with authenticator apps (TOTP), recovery codes and passkeys (WebAuthn), and per-app MFA requirements
- **External identity providers**: sign in with Google or any OpenID Connect provider, with safe account linking
- **Branding**: your name, logo, colors and layout on the sign-in, consent and account pages

**For operators**

- **Secure by default**: only hashes of secrets and tokens stored, strict headers and cookies, and Authora refuses to start with an insecure production configuration
- **Tamper-evident audit log**, sealed into a hash chain you can verify
- **Signing key rotation** without a restart, from key files or fully automatic (keys generated, published ahead, rotated and retired by Authora)
- **Health checks** and documented log events
- **Container images** for the server and its migrations on GitHub Container Registry

## Quick start

You need Docker and OpenSSL.

```sh
git clone https://github.com/DuttonAlan/Authora.git && cd Authora

mkdir -p secrets
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out secrets/signing-key.pem
openssl req -x509 -newkey rsa:2048 -nodes -days 365 -subj "/CN=localhost" \
  -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" -keyout secrets/tls.key -out secrets/tls.crt
chmod 644 secrets/*

cp .env.example .env    # then set POSTGRES_PASSWORD and AUTHORA_ADMIN_PASSWORD
docker compose up --build
```

Open <https://localhost:8443/admin/>, accept the self-signed certificate, and sign in with the administrator from `.env`.

From there, [Your first application](docs/tutorials/first-application.md) signs you in to an app of your own. For production, use the published images `ghcr.io/duttonalan/authora` and `ghcr.io/duttonalan/authora-migrator` and follow [Deploy to production](docs/how-to/deploy-to-production.md).

## Connect an application

Register a Client in the admin interface, then point any OpenID Connect library at Authora. In ASP.NET Core:

```csharp
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie()
    .AddOpenIdConnect(options =>
    {
        options.Authority = "https://auth.example.com";
        options.ClientId = builder.Configuration["Authora:ClientId"];
        options.ClientSecret = builder.Configuration["Authora:ClientSecret"];
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
    });
```

More examples, including a single-page app, are in [Connect an application](docs/how-to/connect-an-application.md) and [Protect an API](docs/how-to/protect-an-api.md).

## Standards

| Area | Supported |
| --- | --- |
| OAuth | OAuth 2.1, PKCE (RFC 7636), Revocation (RFC 7009), Introspection (RFC 7662), Resource Indicators (RFC 8707), JWT Access Tokens (RFC 9068), PAR (RFC 9126), `iss` in responses (RFC 9207), DPoP (RFC 9449) |
| OpenID Connect | Core 1.0, Discovery 1.0, RP-Initiated Logout 1.0, Back-Channel Logout 1.0, and Relying Party of external providers |
| Sign-in | TOTP (RFC 6238), WebAuthn Level 2 (passkeys) |

The OpenID Foundation's conformance suite runs its **Basic OP**, **RP-Initiated Logout OP** and **Back-Channel Logout OP** plans against every pull request, and none of its tests fails. Authora is not certified. Details and known limitations: [Standards and limitations](docs/reference/standards.md).

## Small on purpose

Authora covers sign-in for the applications you run, and leaves out what a small project rarely needs: no self-registration with a password, no passwordless passkey sign-in, no SAML, no dynamic Client registration. The [full list](docs/reference/standards.md#not-supported) is honest about what is missing.

> [!WARNING]
> **Authora is young** and has **not had an independent security audit**. Try it, build on it, and report what you find, but weigh that before you protect production data with it. Read the [security model](docs/explanation/security-model.md) first.

## Documentation

Everything lives in [`docs/`](docs/README.md) and on the website at **<https://authora.alandutton.de/>**:

| | |
| --- | --- |
| **Tutorials** | [Getting started](docs/tutorials/getting-started.md) · [Your first application](docs/tutorials/first-application.md) |
| **How-to guides** | [Deploy to production](docs/how-to/deploy-to-production.md) · [Protect an API](docs/how-to/protect-an-api.md) · [Sign in with Google](docs/how-to/sign-in-with-google.md) · [Require MFA](docs/how-to/require-multi-factor-authentication.md) · [Rotate signing keys](docs/how-to/rotate-signing-keys.md) · [and more](docs/README.md) |
| **Reference** | [Configuration](docs/reference/configuration.md) · [OAuth endpoints](docs/reference/oauth-endpoints.md) · [OpenID Connect](docs/reference/openid-connect.md) · [Admin API](docs/reference/admin-api.md) · [Audit events](docs/reference/audit-events.md) |
| **Explanation** | [Architecture](docs/explanation/architecture.md) · [Access model](docs/explanation/access-model.md) · [Tokens and sessions](docs/explanation/tokens-and-sessions.md) · [Security model](docs/explanation/security-model.md) |

## Contributing

Authora is built in the open and contributions of every size are welcome: a bug report, a typo fix in the docs, a test against your favorite OIDC library, or a new feature.

- Ideas and questions: open an [issue](https://github.com/DuttonAlan/Authora/issues)
- Found a bug? Use the [bug report template](https://github.com/DuttonAlan/Authora/issues/new/choose)
- Want to write code? [CONTRIBUTING.md](CONTRIBUTING.md) shows how to build, test and submit a change
- Please follow the [Code of Conduct](CODE_OF_CONDUCT.md)

## Security

Please **do not** report vulnerabilities in public issues. [SECURITY.md](SECURITY.md) explains how to report them privately.

## License

Authora is [MIT licensed](LICENSE.txt) © Alan Dutton.

<div align="center">

If Authora saves you from writing another login page, consider giving it a ⭐

</div>
