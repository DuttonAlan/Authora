# Use pushed authorization requests

Most applications do not need this: PKCE already protects the sign-in. Use it if your application has a backend and you want to keep the parameters of the authorization request out of the browser, or if a security policy asks for it.

With pushed authorization requests ([RFC 9126](https://www.rfc-editor.org/rfc/rfc9126)), your backend sends the authorization request to Authora directly and the browser only carries a short reference, so nobody can read or change the request's parameters on the way. Libraries that support it find the endpoint in the discovery document; ASP.NET Core 9 and later use it automatically (`PushedAuthorizationBehavior.UseIfAvailable`, the default; `Require` to insist on it).

By hand, the backend posts the usual parameters, authenticated like at the token endpoint:

```sh
curl -s https://auth.example.com/oauth/par \
  -u "$CLIENT_ID:$CLIENT_SECRET" \
  --data-urlencode "response_type=code" \
  --data-urlencode "redirect_uri=https://app.example.com/signin-oidc" \
  --data-urlencode "scope=openid profile email" \
  --data-urlencode "state=$STATE" \
  --data-urlencode "code_challenge=$CODE_CHALLENGE" \
  --data-urlencode "code_challenge_method=S256"
```

```json
{ "request_uri": "urn:ietf:params:oauth:request_uri:…", "expires_in": 60 }
```

and redirects the browser to `https://auth.example.com/oauth/authorize?client_id=$CLIENT_ID&request_uri=…` within `expires_in` seconds. A request_uri works once. Errors in the parameters come back from `/oauth/par` as JSON instead of at the Redirect URI.

To make sure the application never falls back to sending its requests through the browser, an administrator can open the Client in the admin interface and tick **Edit** → **Advanced** → **Require pushed authorization requests** (or `requiresPushedAuthorizationRequests` in the [admin API](../reference/admin-api.md#clients)); `Authora:OAuth:RequirePushedAuthorizationRequests` requires it for all Clients. See [Pushed authorization requests](../reference/oauth-endpoints.md#pushed-authorization-requests).
