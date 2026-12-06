# Validate JWT Access Tokens

This guide shows how an API checks Authora's Access Tokens offline, without a request to Authora per token. It assumes the API is already set up as in [Protect an API](protect-an-api.md) (a Confidential Client with a Resource Identifier that serves its Scopes).

By default Authora's Access Tokens are opaque and checked through introspection. An API can instead receive signed JWTs in the format of [RFC 9068](https://www.rfc-editor.org/rfc/rfc9068). The price: **a JWT cannot be revoked for an API that only checks it offline.** It stays valid until it expires, even after the User signed out, was deactivated, or the Client was disabled. Read [Tokens, Grants and Sessions](../explanation/tokens-and-sessions.md#opaque-or-jwt-access-tokens) before choosing.

## 1. Switch the API to JWTs

In the admin interface, open the API's Client → **API** panel:

- **Advanced** → **Access Token format:** `JWT`
- **Maximum JWT Access Token lifetime (seconds):** how long a JWT for this API may live at most, `900` (15 minutes) by default, at most `86400`. It caps the Access Token lifetime of every Client that requests a token for the API. Shorter means revocation takes effect sooner.

Or with the admin API:

```sh
curl -X PUT https://auth.example.com/api/clients/$ORDERS_API_CLIENT_ID \
  -H "Authorization: Bearer $ADMIN_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"accessTokenFormat": "Jwt", "maxAccessTokenLifetime": 900}'
```

## 2. Request tokens for the API alone

Authora issues a JWT only when the token is meant for **exactly this API**: the `resource` parameter (at the authorization or the token endpoint) names it and nothing else. Every other token stays opaque:

| Request | Token |
|---|---|
| `resource=https://orders.example.com` | JWT |
| `resource=https://orders.example.com&resource=https://billing.example.com` | Opaque |
| `resource=https://orders.example.com&resource=https://auth.example.com/api` | Opaque |
| No `resource` (the token is meant for every API serving its Scopes) | Opaque |

An application that calls several APIs requests one token per API at the token endpoint, e.g. with its Refresh Token:

```sh
curl https://auth.example.com/oauth/token \
  -d grant_type=refresh_token \
  -d client_id="$APP_CLIENT_ID" \
  -d refresh_token="$REFRESH_TOKEN" \
  -d resource=https://orders.example.com
```

Tokens for the admin API, UserInfo and the admin interface (`{Issuer}/api`) are always opaque, so revocation stays immediate where Authora itself is the resource. The token response looks the same for both formats (`token_type` is `Bearer`, or `DPoP` for a token bound with [DPoP](bind-tokens-with-dpop.md)); applications need not know the format.

## 3. Check each token in the API

A JWT Access Token has three Base64url parts. Its header:

```json
{ "alg": "RS256", "kid": "Xb7…", "typ": "at+jwt" }
```

Its claims:

```json
{
  "iss": "https://auth.example.com",
  "sub": "01a1542c-e0b2-7896-b701-241c6b7e3b7b",
  "aud": "https://orders.example.com",
  "client_id": "01a1542d-905a-7baf-82b2-e2db33513106",
  "iat": 1792413634,
  "exp": 1792414534,
  "jti": "01a1542e-8c41-7d3e-9a61-0f2b5c7d4e19",
  "scope": "orders.read",
  "auth_time": 1792413580,
  "acr": "urn:authora:acr:pwd",
  "amr": ["pwd"],
  "roles": ["manager"]
}
```

For each request, reject the token with `401` unless **all** of these hold:

1. **Signature:** `alg` is `RS256`, and the signature verifies with the key of the JWKS (`https://auth.example.com/.well-known/jwks.json`, also named as `jwks_uri` in the discovery document) whose `kid` matches the header. Never accept another `alg`, in particular `none` or `HS256`.
2. **Type:** `typ` is exactly `at+jwt`. ID Tokens are signed with the same keys but have `typ: JWT`, and Logout Tokens `logout+jwt`; checking the type keeps either from being accepted as an Access Token.
3. **Issuer:** `iss` is exactly the Issuer of Authora.
4. **Audience:** `aud` is exactly the API's Resource Identifier. A token for another API is signed by the same keys.
5. **Expiry:** `exp` is in the future. Allow at most a minute of clock skew.
6. **Binding:** if the token has `cnf`, it is bound to a key with DPoP: accept it only as `Authorization: DPoP` with a proof whose key has the thumbprint `cnf.jkt`, see [Accept DPoP-bound tokens in an API](bind-tokens-with-dpop.md#accept-dpop-bound-tokens-in-an-api). Never accept it as a Bearer token.

Then authorize as with introspection: reject with `403` if `scope` lacks the Scope the endpoint needs, and use `sub` for the User. If `sub` equals `client_id`, no User is involved: the Client obtained the token for itself with `client_credentials`, and `auth_time`, `acr` and `amr` are missing. Check this before you look `sub` up as a User: Client Ids and User Ids are both UUIDs, so an API that skips the check treats a service's token as that of a User who does not exist, or, if it creates Users on first sight, gives the service an account of its own ([RFC 9068, Section 5](https://www.rfc-editor.org/rfc/rfc9068#section-5)). `acr` and `amr` tell how the User signed in, e.g. to require `urn:authora:acr:mfa` for sensitive endpoints. `scope` contains only the Scopes the API serves.

`roles` holds the User's [Roles of this API](protect-an-api.md#use-roles-of-the-api), and `groups` their released Groups if the application was granted the Scope `groups`; both are omitted when empty. Both are read **when the token is issued**: a Role removed afterwards stays in the token until it expires, which the API's maximum JWT lifetime bounds.

The token carries no identity claims such as `email` or `name`; they are in the ID Token and at UserInfo, for the application.

Most frameworks do all of this with a JWT bearer handler configured with the Issuer (for discovery) and the audience. Make sure it checks `typ`; many do not by default. In ASP.NET Core, for example:

```csharp
builder.Services.AddAuthentication().AddJwtBearer(options =>
{
    options.Authority = "https://auth.example.com";
    options.Audience = "https://orders.example.com";
    options.TokenValidationParameters.ValidTypes = ["at+jwt"];
    options.MapInboundClaims = false;
});
```

## 4. Cache the keys

Fetch the JWKS once and cache it, for up to an hour. When a token names a `kid` that is not in the cache, fetch the JWKS again (at most once every few minutes, so random `kid`s cannot make the API flood Authora), and reject the token if the key is still unknown. Authora publishes a new key well before it signs with it, see [Rotate signing keys](rotate-signing-keys.md).

## When to introspect anyway

A JWT Access Token is still stored at Authora and can be introspected with the API's credentials, exactly like an opaque one; introspection then reports revocation, sign-out, deactivated Users and disabled Clients at once. Introspect in addition to the offline check where a revoked token must not work for the rest of its lifetime, e.g. before payments, deleting data or changing permissions. For everything else, the maximum lifetime of step 1 bounds how long a revoked token keeps working.

## Related

- [OAuth endpoints: JWT Access Tokens](../reference/oauth-endpoints.md#jwt-access-tokens)
- [OpenID Connect: signing keys and JWKS](../reference/openid-connect.md#signing-keys-and-jwks)
- [Tokens, Grants and Sessions](../explanation/tokens-and-sessions.md#opaque-or-jwt-access-tokens)
