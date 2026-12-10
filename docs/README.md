# Authora documentation

The documentation follows the [Diátaxis](https://diataxis.fr/) framework and has four parts. Each part answers a different kind of question, so pick the one that fits what you need right now.

| Part | Read it when you want to… |
|---|---|
| [Tutorials](#tutorials) | learn Authora by doing, step by step, from nothing to a working result |
| [How-to guides](#how-to-guides) | get a specific job done, e.g. deploy Authora or rotate a key |
| [Reference](#reference) | look up exact facts: settings, endpoints, claims, events |
| [Explanation](#explanation) | understand how Authora works and why it is designed that way |

## Tutorials

Start here if you are new to Authora.

1. [Getting started](tutorials/getting-started.md): run Authora with Docker Compose and sign in to the admin interface.
2. [Your first application](tutorials/first-application.md): register an application, sign a user in with the Authorization Code flow and PKCE, and read the ID Token and UserInfo.

## How-to guides

Running Authora:

- [Deploy to production](how-to/deploy-to-production.md)
- [Configure a reverse proxy](how-to/configure-a-reverse-proxy.md)
- [Monitor Authora](how-to/monitor-authora.md)
- [Apply database migrations and upgrade](how-to/upgrade-authora.md)
- [Persist Data Protection keys](how-to/persist-data-protection-keys.md)
- [Rotate signing keys](how-to/rotate-signing-keys.md)
- [Back up and restore](how-to/back-up-and-restore.md)
- [Run Authora from source](how-to/run-from-source.md)

Using Authora:

- [Connect an application](how-to/connect-an-application.md)
- [Protect an API with introspection](how-to/protect-an-api.md)
- [Manage users and access](how-to/manage-users-and-access.md)
- [Choose how Users sign in](how-to/configure-sign-in.md)
- [Allow self-registration](how-to/allow-self-registration.md)
- [Require multi-factor authentication](how-to/require-multi-factor-authentication.md)
- [Sign in with Google](how-to/sign-in-with-google.md)
- [Add an external identity provider](how-to/add-an-external-identity-provider.md)
- [Call the admin API](how-to/call-the-admin-api.md)
- [Customize the sign-in pages](how-to/customize-the-sign-in-pages.md)
- [Customize the emails](how-to/customize-the-emails.md)

Advanced, for special requirements. A typical installation needs none of these:

- [Receive back-channel logout](how-to/receive-back-channel-logout.md)
- [Validate JWT Access Tokens](how-to/validate-jwt-access-tokens.md)
- [Use pushed authorization requests](how-to/use-pushed-authorization-requests.md)
- [Bind tokens with DPoP](how-to/bind-tokens-with-dpop.md)
- [Run several instances](how-to/run-several-instances.md)
- [Stream audit events to your systems](how-to/stream-audit-events.md)
- [Check the integrity of the audit log](how-to/verify-the-audit-log.md)
- [Run the conformance tests](how-to/run-the-conformance-tests.md)

## Reference

- [Configuration](reference/configuration.md): every setting, its default and its limits
- [OAuth endpoints](reference/oauth-endpoints.md): authorize, token, revoke, introspect
- [OpenID Connect](reference/openid-connect.md): discovery, Scopes and claims, ID Tokens, UserInfo, JWKS
- [Admin API](reference/admin-api.md): endpoints and the Permission each one needs
- [Audit events](reference/audit-events.md): event types, fields, search and verification
- [HTTP security headers and cookies](reference/http-security.md)
- [Health checks](reference/health-checks.md)
- [Log events](reference/log-events.md)
- [Metrics and traces](reference/telemetry.md): every instrument, span and attribute, and what is never recorded
- [Standards and limitations](reference/standards.md)

## Explanation

- [Architecture](explanation/architecture.md)
- [The access model](explanation/access-model.md): Users, Groups, Roles, Permissions, Scopes and Clients
- [Tokens, Grants and Sessions](explanation/tokens-and-sessions.md)
- [Security model](explanation/security-model.md)
- [The admin interface](explanation/admin-interface.md)
- [Audit log integrity](explanation/audit-log-integrity.md)

## Terms

Authora capitalizes the names of its own objects (User, Group, Role, Permission, Scope, Client, Grant, Session) to tell them apart from the everyday words. A *Client* is an application registered at Authora; a *User* is a person who signs in to Authora.
