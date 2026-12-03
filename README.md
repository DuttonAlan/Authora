# Authora

### Identity. Access. Control.

[![Build](https://github.com/DuttonAlan/Authora/actions/workflows/build.yml/badge.svg)](https://github.com/DuttonAlan/Authora/actions/workflows/build.yml)
[![CodeQL](https://github.com/DuttonAlan/Authora/actions/workflows/codeql.yml/badge.svg)](https://github.com/DuttonAlan/Authora/actions/workflows/codeql.yml)
[![OpenID conformance: Basic OP, RP-Initiated Logout, Back-Channel Logout](https://github.com/DuttonAlan/Authora/actions/workflows/conformance.yml/badge.svg)](docs/reference/standards.md#conformance-testing)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE.txt)

Authora is a lightweight, self-hosted **identity and access management (IAM)** server for small projects and applications: an **OAuth 2.1** authorization server and **OpenID Connect** provider with an admin interface, built on .NET 10 and PostgreSQL.

Your applications let users sign in through Authora instead of each building their own authentication.

> **Project status: early.** Authora is young and has **not had an independent security audit**. Try it, build on it, report what you find, but weigh that before you protect production data with it. See the [security model](docs/explanation/security-model.md) and [what is not supported yet](docs/reference/standards.md#not-supported).

## Features

- 🔐 **OAuth 2.1 and OpenID Connect**: Authorization Code flow with PKCE required by default, rotating Refresh Tokens with reuse detection, ID Tokens, UserInfo, discovery, revocation and introspection
- 👤 **Users, Groups and Roles**: manage who may administer Authora, with fine-grained Permissions
- 📱 **Two-step verification**: Users protect their account with an authenticator app (TOTP), with single-use recovery codes as a fallback, or with phishing-resistant passkeys (WebAuthn)
- 🌐 **External identity providers**: let people sign in with Google or any other OpenID Connect provider, link those accounts to existing Users safely, or let them sign up
- 🚪 **Sign-out that reaches your applications**: signing out revokes the tokens of the Session, and back-channel logout tells your applications
- 🔑 **Applications**: register public and confidential Clients with exact Redirect URIs, allowed Scopes and expiring Secrets
- 🖥️ **Admin interface** at `/admin`, which never exposes tokens to the browser
- 📜 **Tamper-evident audit log** of sign-ins and every administrative change
- 🛡️ **Secure by default**: opaque Access Tokens that are revoked instantly (JWT Access Tokens per API, opt-in), only hashes stored, strict headers and cookies, and refusal to start with an insecure configuration
- 🏠 **Self-hosted**: one container and one PostgreSQL database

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

The [Getting started tutorial](docs/tutorials/getting-started.md) walks through these steps, and [Your first application](docs/tutorials/first-application.md) signs you in to an application of your own.

## Documentation

The [documentation](docs/README.md), also on the website at <https://authora.alandutton.de/>, has four parts:

- **Tutorials**: [Getting started](docs/tutorials/getting-started.md), [Your first application](docs/tutorials/first-application.md)
- **How-to guides**: [deploy to production](docs/how-to/deploy-to-production.md), [connect an application](docs/how-to/connect-an-application.md), [protect an API](docs/how-to/protect-an-api.md), [rotate signing keys](docs/how-to/rotate-signing-keys.md), [back up and restore](docs/how-to/back-up-and-restore.md), and more
- **Reference**: [configuration](docs/reference/configuration.md), [OAuth endpoints](docs/reference/oauth-endpoints.md), [OpenID Connect](docs/reference/openid-connect.md), [admin API](docs/reference/admin-api.md), [audit events](docs/reference/audit-events.md)
- **Explanation**: [architecture](docs/explanation/architecture.md), [access model](docs/explanation/access-model.md), [tokens and sessions](docs/explanation/tokens-and-sessions.md), [security model](docs/explanation/security-model.md)

## Supported standards

OAuth 2.1 (Authorization Code with PKCE, Refresh Tokens, Client Credentials), RFC 7636 (PKCE, `S256`), RFC 7009 (revocation), RFC 7662 (introspection), RFC 9207 (`iss` in the authorization response), OpenID Connect Core 1.0, Discovery 1.0, RP-Initiated Logout 1.0 and Back-Channel Logout 1.0, as Relying Party of external OpenID Connect providers, RFC 6238 (TOTP) and WebAuthn Level 2 (passkeys). Details: [Standards and limitations](docs/reference/standards.md).

The OpenID Foundation's conformance suite runs its **Basic OP**, **RP-Initiated Logout OP** and **Back-Channel Logout OP** test plans against every pull request; no test fails, and the documented warnings and skips are listed in [Conformance testing](docs/reference/standards.md#conformance-testing). Authora is not certified.

## Roadmap

Planned releases, roughly in this order. Each release is a [milestone](https://github.com/DuttonAlan/Authora/milestones) with one issue per feature:

- [**0.2 – Usable by real applications**](https://github.com/DuttonAlan/Authora/milestone/1) (released, see the [changelog](CHANGELOG.md)): RP-initiated logout, client credentials grant, email delivery, self-service password change and reset, email verification, remembered consent, OpenID conformance tests in CI
- [**0.3 – Stronger sign-in**](https://github.com/DuttonAlan/Authora/milestone/2) (released, see the [changelog](CHANGELOG.md)): multi-factor authentication with TOTP and recovery codes, passkeys as a second factor, `amr`/`acr` and MFA requirements, self-service email verification links
- [**0.4 – Federation**](https://github.com/DuttonAlan/Authora/milestone/3) (released, see the [changelog](CHANGELOG.md)): sign-in through external OpenID Connect providers (starting with Google), account linking, back-channel logout
- [**0.5 – APIs and the access model**](https://github.com/DuttonAlan/Authora/milestone/4): audience-restricted Access Tokens (RFC 8707), optional JWT Access Tokens (RFC 9068), API Roles and Groups as claims, pushed authorization requests (RFC 9126), DPoP (RFC 9449)
- [**0.6 – Operations**](https://github.com/DuttonAlan/Authora/milestone/5): automatic signing key rotation, OpenTelemetry, audit event export, running several instances

Ideas and feedback are welcome in [issues](https://github.com/DuttonAlan/Authora/issues).

## Contributing

Contributions are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) for how to build, test and submit changes, and follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Security

Please do **not** report vulnerabilities in public issues. See [SECURITY.md](SECURITY.md) for how to report them privately.

## License

[MIT](LICENSE.txt) © Alan Dutton
