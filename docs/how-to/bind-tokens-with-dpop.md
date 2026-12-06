# Bind tokens with DPoP

This guide shows how an application binds its tokens to a key it holds with DPoP ([RFC 9449](https://www.rfc-editor.org/rfc/rfc9449)), and how an API accepts such tokens. It assumes an application connected as in [Connect an application](connect-an-application.md) and, for the API part, an API set up as in [Protect an API](protect-an-api.md).

A normal Access Token is a *bearer* token: whoever holds it can use it. A DPoP-bound token is only accepted together with a fresh **proof**, a small JWT signed with the application's private key. A token stolen from a log, a proxy or a compromised API is useless without that key. Why and when this matters is explained in [Tokens, Grants and Sessions](../explanation/tokens-and-sessions.md#bearer-and-dpop-bound-tokens).

DPoP is optional by default: an application that sends a proof gets a bound token, one that does not gets a Bearer token, as before.

## 1. Create a key pair

The application creates an asymmetric key pair once, e.g. at start-up or per sign-in, and keeps the private key where it cannot be read: in a browser a non-extractable `CryptoKey` from the Web Crypto API (stored in IndexedDB to survive a reload), on a server in its key store. Authora accepts these algorithms (`dpop_signing_alg_values_supported` in the discovery document):

| `alg` | Key |
|---|---|
| `ES256` | EC P-256 (recommended) |
| `ES384` | EC P-384 |
| `RS256`, `PS256` | RSA, 2048 to 8192 bits |

Authora identifies the key by its JWK SHA-256 Thumbprint ([RFC 7638](https://www.rfc-editor.org/rfc/rfc7638)), e.g. `0ZcOCORZNYy-DWpqq30jZyJGHTN0d2HglBV3uiguA4I`. Most OAuth libraries with DPoP support compute it, create the proofs and handle nonces for you; use one if you can.

## 2. Send a proof with each token request

A proof is a JWT whose header carries the **public** key and whose claims describe the request:

```json
{
  "typ": "dpop+jwt",
  "alg": "ES256",
  "jwk": { "kty": "EC", "crv": "P-256", "x": "l8tFrhx-34tV3hRICRDY9zCkDlpBhF42UQUfWVAWBFs", "y": "9VE4jf_Ok_o64zbTTlcuNJajHmt6v9TDVrU0CdvGRDA" }
}
```

```json
{
  "jti": "e1j3V_bKic8-LAEB",
  "htm": "POST",
  "htu": "https://auth.example.com/oauth/token",
  "iat": 1792413634
}
```

- `jti` is unique per proof. **Every proof is accepted once**; sending it again fails, also at another instance of Authora.
- `htm` is the HTTP method, `htu` the URL of the request without query and fragment, below the Issuer of Authora.
- `iat` is the current time. Authora accepts proofs whose `iat` is at most `Authora:Dpop:ProofLifetime` (60 seconds) away from its own clock, so keep the clock synchronized.

Send it in the `DPoP` header of the token request:

```sh
curl https://auth.example.com/oauth/token \
  -H "DPoP: $PROOF" \
  -d grant_type=authorization_code \
  -d client_id="$APP_CLIENT_ID" \
  -d code="$CODE" \
  -d redirect_uri=https://app.example.com/callback \
  -d code_verifier="$CODE_VERIFIER"
```

The response says that the token is bound:

```json
{
  "access_token": "Kz8…",
  "token_type": "DPoP",
  "expires_in": 3600,
  "refresh_token": "Rf1…",
  "scope": "openid profile"
}
```

The same works for `refresh_token` and `client_credentials`. An invalid proof is answered with `400` and `invalid_dpop_proof`, before the code or Refresh Token is used, so the application can retry with a correct one.

### Refresh Tokens of Public Clients are bound too

For a Public Client (an SPA or a native app), Authora also binds the **Refresh Token** to the key: refreshing then needs a proof of the same key, otherwise `invalid_grant`, and the new Refresh Token keeps the binding. Keep the key for as long as the Refresh Token. A Confidential Client authenticates on every refresh anyway, so its Refresh Token is not bound; it can refresh with or without a proof and gets a bound or a Bearer Access Token accordingly.

### Bind the Authorization Code as well

The code passes through the browser. To make a stolen code useless, name the key already in the authorization request with `dpop_jkt`, its thumbprint:

```text
https://auth.example.com/oauth/authorize?client_id=…&response_type=code&…&dpop_jkt=0ZcOCORZNYy-DWpqq30jZyJGHTN0d2HglBV3uiguA4I
```

The code can then only be exchanged with a proof of that key (`invalid_grant` otherwise). With [pushed authorization requests](use-pushed-authorization-requests.md), send a proof (`htu` is `https://auth.example.com/oauth/par`) in the `DPoP` header of `POST /oauth/par` instead: Authora binds the code to its key. If you send both, they must name the same key.

### Require DPoP for a Client

Once the application always sends proofs, require them, so that a token request without one is rejected with `invalid_dpop_proof`. In the admin interface open the Client and tick **Edit** → **Advanced** → **Require DPoP**, or:

```sh
curl -X PUT https://auth.example.com/api/clients/$APP_CLIENT_ID \
  -H "Authorization: Bearer $ADMIN_TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"requiresDpop": true}'
```

The Client of the admin interface (`Authora Admin UI`) cannot require it (`409 Conflict`): it keeps its tokens on the server and sends no proofs, so requiring them would lock every administrator out.

Requiring DPoP makes every token of the Client bound, but a binding only protects a token at an API that checks the proof. An API that introspects tokens and only looks at `active` accepts a stolen bound token like a Bearer token. Before you rely on DPoP, make sure every API the Client calls [accepts DPoP-bound tokens](#accept-dpop-bound-tokens-in-an-api), and rejects a token with `cnf` that comes without a proof.

## 3. Call APIs with the bound token

A bound token is sent with the `DPoP` scheme instead of `Bearer`, together with a new proof for each request. At a resource the proof also contains `ath`, the Base64url SHA-256 hash of the Access Token:

```json
{
  "jti": "Qm0a3-7xK2fhS1Rt",
  "htm": "GET",
  "htu": "https://auth.example.com/oauth/userinfo",
  "iat": 1792413700,
  "ath": "fUHyO2r2Z3DZ53EsNrWBb0xWXoaNy59IiKCAqksmQEo"
}
```

```sh
curl https://auth.example.com/oauth/userinfo \
  -H "Authorization: DPoP $ACCESS_TOKEN" \
  -H "DPoP: $PROOF"
```

Authora's own resources, UserInfo and the admin API, accept bound tokens this way. A bound token sent as `Bearer` is rejected with `401 invalid_token`, and so is a Bearer token sent with the `DPoP` scheme. An invalid proof is answered with `401` and `WWW-Authenticate: DPoP error="invalid_dpop_proof"`.

## 4. Handle server nonces

With `Authora:Dpop:RequireNonce` set to `true` (off by default), proofs must also contain a `nonce` claim from Authora, which keeps proofs from being made in advance, e.g. by malware that can use the key but not read it. A proof without a valid nonce is answered with `use_dpop_nonce` and a fresh nonce in the `DPoP-Nonce` header:

```http
HTTP/1.1 400 Bad Request
DPoP-Nonce: CfDJ8M6dWx…
Content-Type: application/json

{"error":"use_dpop_nonce","error_description":"The DPoP proof must contain the nonce of the DPoP-Nonce header."}
```

The application creates a new proof with that `nonce` and sends the request again. At UserInfo and the admin API the same comes as `401` with `WWW-Authenticate: DPoP error="use_dpop_nonce"`. Successful responses of the token endpoint carry the current nonce too; switch to it when it changes. A nonce is accepted for 5 to 10 minutes. All instances of Authora must share the Data Protection keys (`Authora:DataProtection`, see [Persist Data Protection keys](persist-data-protection-keys.md)), or a nonce issued by one is rejected by another.

## Accept DPoP-bound tokens in an API

An API that receives bound tokens checks the proof itself. For each request with `Authorization: DPoP <token>` and a `DPoP` header:

1. **Exactly one** `DPoP` header.
2. **The proof** has `typ: dpop+jwt`, an `alg` from the table above, and a `jwk` with a public key only; its signature verifies with that key.
3. **The request:** `htm` is the request's method and `htu` its URL without query and fragment; `iat` is within a minute or so of the API's clock.
4. **The token:** `ath` is the Base64url SHA-256 hash of the Access Token.
5. **The binding:** the JWK Thumbprint of the proof's key equals the token's `cnf.jkt`, from the introspection response or, for a [JWT Access Token](validate-jwt-access-tokens.md), from the token itself:

   ```json
   { "active": true, "token_type": "DPoP", "cnf": { "jkt": "0ZcOCORZNYy-DWpqq30jZyJGHTN0d2HglBV3uiguA4I" }, "…": "…" }
   ```

6. **Replay:** the API has not seen this `jti` for this key within the accepted `iat` window. Keep the seen values in storage all instances share.

Reject a token with `cnf` that arrives with the `Bearer` scheme: accepting it would throw away the protection. Answer failures with `401` and `WWW-Authenticate: DPoP error="invalid_token"` or `error="invalid_dpop_proof"`, and advertise the scheme with `WWW-Authenticate: DPoP algs="ES256 ES384 RS256 PS256"` when no token was sent. ASP.NET Core and most other frameworks have libraries for these checks.

## Troubleshooting

| Response | Cause |
|---|---|
| `invalid_dpop_proof`: htu does not match the URI of the request | `htu` must be the URL under the Issuer of Authora, also behind a reverse proxy, e.g. `https://auth.example.com/oauth/token`. |
| `invalid_dpop_proof`: iat is too far in the past or the future | The clock of the application is off by more than `Authora:Dpop:ProofLifetime`. |
| `invalid_dpop_proof`: it was used before | A proof was sent twice, e.g. by a retry. Create a new proof for every request. |
| `invalid_dpop_proof`: the jwk header must contain only the public key | The private key was put into the header. Treat it as compromised and create a new key pair. |
| `invalid_grant` on refresh | The Refresh Token of a Public Client is bound, and the proof is missing or signed by another key, e.g. after the key was lost. Sign the User in again. |
| `401 invalid_token` at UserInfo or the admin API | A bound token was sent as `Bearer`, or a Bearer token with the `DPoP` scheme. |

Rejected proofs are logged with Event Id 22001, replays with 22002 and the audit event `oauth.dpop-proof-replayed`, see [Log events](../reference/log-events.md#dpop) and [Audit events](../reference/audit-events.md).
