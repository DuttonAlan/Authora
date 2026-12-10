# The access model

Authora answers two different questions, and it uses different objects for each:

1. **Which application may act for which user, and how far?** This is OAuth: *Clients*, *Scopes* and *Grants*.
2. **Who may administer Authora itself?** This is role-based access control: *Roles*, *Groups* and *Permissions*.

Keeping the two apart is the most important thing to understand about Authora's model.

## Users

A *User* is a person who signs in with an Email and a password, or through an account at an external identity provider linked to the User. A User has a fixed Id (`sub` in tokens), which never changes, even if the Email does. Applications should recognize users by this Id.

A User can come into existence in three ways: an administrator creates them (by inviting them by email, or with an initial password), they register themselves on the sign-in page while [self-registration](../how-to/allow-self-registration.md) is on, or they sign up on their first sign-in through an identity provider that allows it (just-in-time provisioning). A self-registered User exists only once they opened the link sent to their Email, so their Email is verified; they get no Roles or Groups, and with approval required they wait until an administrator approves them. Signed-up Users have no password until they set one, a verified Email from the provider, and the provider's default Groups. An account at a provider is never attached to an existing User just because the Emails match: the person must sign in to that User with its existing methods first, see [Security model](security-model.md#an-email-never-links-an-account). A User who signs in without a password always keeps at least one linked account, so they cannot lock themselves out.

A User is active, inactive (has not signed in for a while, but still can), awaiting approval (registered themselves and cannot sign in until an administrator approves them; unlike a deactivated User, they never had access, so they are approved rather than activated), deactivated (cannot sign in until an administrator activates them again) or deleted. Deleting cannot be undone: the User can never sign in again and their Email is free for a new User. The record itself is kept, so the audit log still makes sense.

## Clients, Scopes and Grants: access for applications

A *Client* is an application registered at Authora. It is either:

- **Confidential:** runs on a server and can keep a Secret, e.g. a web application's backend or an API.
- **Public:** runs on the user's device and cannot keep a Secret, e.g. a single-page app, mobile or desktop app. It proves itself with PKCE only.

A *Scope* names a kind of access, e.g. `orders.read`, or a set of identity claims, e.g. `profile`. An administrator decides which Scopes each Client may request (*allowed Scopes*). The user then approves the request on the consent screen.

Authora remembers the approval as the user's *Consent* for the Client: the Scopes this User allowed this Client. While a Client requests only Scopes the Consent contains, the user is not asked again; a request for a further Scope shows the consent screen, and approving it adds the Scope. A Consent lasts until the user withdraws it under *Connected applications* (`/account/consents`) or an administrator revokes it (`users.manage-access`). Deleting a Scope removes it from every Consent, so a new Scope that reuses the Name is asked for again.

Each sign-in through the Client creates a *Grant*: the family of tokens the Client gets from that sign-in, so they can be revoked together. A Grant ends; the Consent stays. Revoking a Consent also revokes the Grants of that User for that Client, so the Client loses access right away instead of keeping it until its Refresh Token expires. See [Tokens, Grants and Sessions](tokens-and-sessions.md).

An API (resource server) is also registered as a Confidential Client and *serves* the Scopes it protects. It can only introspect tokens that are meant for it and contain a Scope it serves, and sees only those Scopes.

Which APIs a token is meant for is its *audience* ([RFC 8707](https://www.rfc-editor.org/rfc/rfc8707)). An API that has a *Resource Identifier*, e.g. `https://orders.example.com`, can be named with the `resource` parameter: the token is then meant only for the named APIs and keeps only the Scopes they serve. Authora itself is the resource `{Issuer}/api` and serves the System Scopes for the admin API and UserInfo, which accept only tokens meant for Authora. A token requested without `resource` is meant for every Client that served one of its Scopes when it was issued (and for Authora if it has a System Scope), so applications that never send `resource` keep working; an API can opt out of this with *Require the resource parameter*. The audience is stored as Client Ids, so changing a Resource Identifier does not affect existing tokens, and serving a Scope later does not reveal tokens issued before.

Named resources narrow a token; they never widen it. Consent is still about Scopes: an application cannot get a Scope the User did not approve by naming another API, and a token request can only name APIs that the authorization request named, if it named any.

A Confidential Client can also act for itself, without any user, if an administrator allows it the Grant Type *Client Credentials*: a backend service then gets a token with the Scopes it is allowed, and its Grant has no User. Such tokens never carry a user's identity (no `openid`, no UserInfo) and never reach the admin API. See [Protect an API](../how-to/protect-an-api.md#call-the-api-from-a-backend-service).

So for applications, Authora decides **who the user is** and **which Scopes the application holds**. What the user may do inside the application, e.g. which orders they may see, is the application's decision, based on the User Id, or on the API Roles and Groups Authora releases to it, see [API Roles and released Groups](#api-roles-and-released-groups-authorization-for-applications).

## Roles, Groups and Permissions: access to Authora

*Permissions* are fixed rights in Authora's admin API, such as `users.create` or `clients.manage-secrets`. Authora defines them; administrators cannot create new ones.

A *Role* bundles Permissions. A User gets Roles directly or as a member of a *Group*, and their effective Permissions are the union of all of them.

The System Role `admin` always holds every Permission and cannot be changed, deleted or given to a Group. Authora refuses to remove the last User who can sign in with it, so nobody can lock everyone out.

**Authora's admin Roles and Permissions are never put into tokens and never passed to applications.** They only decide what a User may do through the admin API, which checks them on every request. Releasing them would put administrative rights in the same list as application rights, tell every application who the administrators are, and keep rights in tokens after they are removed.

### API Roles and released Groups: authorization for applications

Applications that want Authora to manage their own roles get two things that are separate from the admin model:

- **API Roles.** An API (a Client with a Resource Identifier) defines its own Roles, e.g. `manager` and `viewer` for the Orders API, on its page in the admin interface or with `POST /api/clients/{id}/api-roles`. They are assigned to Users and Groups like admin Roles, and a User's effective API Roles are the direct ones plus those of their Groups. They are released as the claim `roles` **only in Access Tokens meant for that API**: the Orders API never learns which Billing API Roles a User has. Assigning them needs Permissions of their own, `users.assign-api-roles` and `groups.assign-api-roles`, because they are rights in the applications, which Authora's Roles do not compare with: someone who may hand out Authora's Roles is not automatically trusted with every application. API Roles hold no Permissions, so the usual rule below only checks that the caller holds the User's Permissions, plus one more: nobody except an administrator gives themselves API Roles, neither directly, nor by assigning them to a Group they are in or could join by signing up through an identity provider (a default Group), nor by joining a Group that has them (adding members to such a Group needs `groups.assign-api-roles` as well).
- **Released Groups.** A Group marked *Released to applications* has its Name in the claim `groups` for Clients granted the System Scope `groups`, which is allowed per Client and approved on the consent screen like `profile` or `email`. Groups that only organize administration stay internal, because releasing is off by default.

When the claims are read matters:

| Where | `roles` | `groups` |
|---|---|---|
| Introspection of an opaque Access Token | Live, for the calling API if it is in the audience | Live, if the Grant has `groups` |
| JWT Access Token | When the token is issued | When the token is issued, if the Grant has `groups` |
| ID Token | Never | When the token is issued, if `groups` was granted |
| UserInfo | Never | Live, if the Access Token has `groups` |

So a change to an assignment reaches APIs that introspect at once, and JWTs and ID Tokens when they are renewed. Tokens a Client obtains for itself (`client_credentials`) have no User and carry neither claim, and a deactivated or deleted User has none. The exact claims are in [OpenID Connect](../reference/openid-connect.md#groups) and [OAuth endpoints](../reference/oauth-endpoints.md#introspection).

### Nobody grants more than they hold

Permissions can be delegated, e.g. a help desk Role with `users.set-password` and `users.manage-access`. Such a Permission must not become a way to more rights, so the admin API compares every change that gives out rights or acts on a User with the caller's own effective Permissions:

- a caller can only assign a Role, or add a User to a Group, if they hold every Permission it brings, and only grant a Permission to a Role that they hold themselves;
- a caller can only act on a User (set the password, deactivate, update, delete, remove a Role, …) whose effective Permissions they all hold too;
- only an administrator can assign `admin` or act on an administrator, and administrators are never restricted.

A help desk User can therefore reset the passwords of ordinary Users, but not of an administrator or of a colleague with more Permissions. A denied change returns `403` with the reason and is recorded in the audit log. The exact rules are in [Admin API](../reference/admin-api.md#nobody-grants-more-than-they-hold).

One Permission is equivalent to `admin` anyway: `clients.manage-first-party` lets its holder skip the consent screen for a Client they control, and so collect the codes of any signed-in User. Only an administrator can give it out, and should give it only to administrators.

`webhooks.manage` is held to the same rule. A webhook sends audit events, with the e-mail addresses and IP addresses of their actors, to any URL. Only an administrator can give it out, and its holder can read every event that their webhooks match. See [Stream audit events](../how-to/stream-audit-events.md).

## How the two meet: `authora.admin`

The admin API is protected by both models at once:

1. The request needs an Access Token with the Scope `authora.admin`, issued to a Client that is allowed that Scope. This is the OAuth side: *this application may manage Authora on this User's behalf.*
2. The User behind the token needs the Permission for the action. This is the RBAC side: *this User may do this.*

Neither is enough on its own. A Client allowed `authora.admin` can do nothing for a User without Permissions, and a User with Permissions cannot use an application that is not allowed `authora.admin`.

## First-party and third-party Clients

By default, a Client is *third-party*: the user is asked for consent the first time and whenever it requests a Scope the user has not approved yet. An administrator can mark a Client as *first-party*, for applications run by the same organization as Authora, like the admin interface. First-party Clients skip the consent screen. Because that is powerful, it needs a Permission of its own and locks the Client's Redirect URIs and Scopes; see [Security model](security-model.md#first-party-clients).
