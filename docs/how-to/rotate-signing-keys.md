# Rotate signing keys

Authora signs ID Tokens, Logout Tokens and [JWT Access Tokens](validate-jwt-access-tokens.md) with an RSA key. By default the key comes from a PEM file that you create and replace; this guide shows how to replace it without a restart and without breaking tokens already issued, and what to do if a key is compromised. Alternatively, [let Authora rotate keys](#let-authora-rotate-keys) itself.

Opaque Access Tokens and Refresh Tokens are not signed, so rotating keys never affects them.

## Let Authora rotate keys

With `Authora:Oidc:KeyManagement` set to `Automatic`, Authora generates its keys, publishes them, rotates them on a schedule and retires them. The keys are stored in the database (`auth.signing_keys`), so every instance uses the same set; their private parts are encrypted with the [Data Protection keys](persist-data-protection-keys.md).

```json
"Oidc": {
  "KeyManagement": "Automatic"
}
```

Outside `Development`, Authora only starts in this mode if `Authora:DataProtection:KeysPath` is set: keys in the home directory of a container are lost on a restart, and with them every signing key. `SigningKeyPath` must not be set.

Each key goes through these states:

1. **Next:** published in the JWKS, but not signing yet, for at least `Authora:Oidc:AutomaticKeys:PublishLead` (default 2 days). Every Client that caches the JWKS (up to one hour) knows the key before the first token signed with it arrives.
2. **Active:** the one key that signs, for `Authora:Oidc:AutomaticKeys:RotationInterval` (default 90 days).
3. **Retired:** no longer signs, but stays published for `Authora:Oidc:AutomaticKeys:RetainFor` (default 2 days, at least the longest token lifetime plus one hour), so tokens it signed can still be verified.
4. **Removed:** no longer published; its private key is deleted. The row with the public key stays for the audit trail until the [cleanup](../reference/configuration.md#cleanup) deletes it after `Authora:Cleanup:AuditRetention`.

Every instance runs the maintenance every `Authora:Oidc:KeyReloadInterval` (default 1 minute) under a database lock, so only one changes the keys at a time: it creates the first key (active at once), creates a next key once the rotation is due within the publish lead, records the promotion when the next key's time has come, and removes retired keys after the retention. Every instance then reads the keys again, so a new active key reaches all of them within one interval; since the key was published days before, an instance that still signs with the previous key for a moment is harmless.

The keys and their schedule are shown in the admin interface under **Settings** → **Signing keys** and by `GET /api/signing-keys`. Every change is recorded in the audit log (`signing-key.created`, `signing-key.activated`, `signing-key.retired`, `signing-key.removed`, `signing-key.revoked`) and logged (events 25001 – 25016). The health check `signing-keys` is `Degraded` if no next key was published although the rotation is due, and `Unhealthy` if the instance cannot decrypt the active key.

### Rotate now

**Rotate now** in the admin interface, or `POST /api/signing-keys/rotate` (Permission `signing-keys.rotate`), creates a next key at once. It signs after the publish lead, like a scheduled one; until then nothing changes for Clients. Only one next key can wait at a time.

### Revoke a compromised key

**Revoke** in the admin interface, or `POST /api/signing-keys/{id}/revoke`, removes a key from the JWKS at once and deletes its private key. If it was the active key, the next key signs from now on, or a new one if there is none, without a lead time: tokens signed with the revoked key stop validating as soon as Clients fetch the JWKS again, and Clients that cached the JWKS reject the new tokens until they do. Other instances switch within `KeyReloadInterval`. Then sign Users out if forged ID Tokens may have been accepted, see [Compromised key](#compromised-key).

### Lost Data Protection keys

Without the Data Protection keys that encrypted them, the stored signing keys cannot be decrypted. The health check reports `Unhealthy` and events 25012 and 25006 are logged; an hour after the active key was created, Authora generates a new key that is active at once (reason `Recovery` in the audit log), and every Client has to fetch the JWKS again. Unlike lost secrets of authenticator apps, this is recoverable without anyone's help. If only some instances cannot decrypt the keys, their Data Protection keys differ: give every instance the same `Authora:DataProtection:KeysPath` and certificate.

## Switch from key files to automatic keys

1. Make sure `Authora:DataProtection:KeysPath` is set, shared by all instances and backed up.
2. Move the current key file to `AdditionalKeyPaths`, remove `SigningKeyPath` and set `KeyManagement` to `Automatic`; a file with only the public key is enough:

   ```json
   "Oidc": {
     "KeyManagement": "Automatic",
     "AdditionalKeyPaths": [ "/run/secrets/signing-key-2026-05.pub.pem" ]
   }
   ```

3. Restart all instances. The first one generates a key that signs at once; the old key stays published, so tokens it signed are still accepted. A Client that cached the JWKS in the last hour does not know the new key yet and fetches the JWKS again when it sees the unknown `kid`; Clients that do not do this reject ID Tokens for up to an hour.
4. **Wait** at least the longest lifetime of a token the old key signed (see step 4 of the routine rotation below), then remove it from `AdditionalKeyPaths`.

To switch back, create a key file, set it as `SigningKeyPath`, remove `KeyManagement` and restart. The keys in the database are no longer published then, so tokens they signed stop validating.

## Rotate key files

### How Authora picks up key changes

Every instance checks the key files and their paths every `Authora:Oidc:KeyReloadInterval` (default 1 minute) and uses changed keys from then on. If a changed file cannot be loaded, e.g. because it is half written, the instance keeps its previous keys, logs event 9003 and reports the health check `signing-keys` as `Degraded` until the files are fixed.

Replace files by writing a new file and renaming it over the old one (Kubernetes does this for mounted secrets), so no instance reads a half-written file. Paths changed in `appsettings.json` are picked up too; environment variables are only read at startup.

### Routine rotation

1. **Publish the new key.** Create it and add it to `Authora:Oidc:AdditionalKeyPaths`:

   ```sh
   openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out signing-key-2026-11.pem
   ```

   ```json
   "Oidc": {
     "SigningKeyPath": "/run/secrets/signing-key-2026-05.pem",
     "AdditionalKeyPaths": [ "/run/secrets/signing-key-2026-11.pem" ]
   }
   ```

   The new key now appears in the JWKS, but does not sign anything yet.

2. **Wait** at least `KeyReloadInterval` plus one hour. The JWKS may be cached for an hour, so this gives every instance and every Client time to learn the new key. With [several instances](run-several-instances.md), check that every instance has the new file before you switch: if one signs with a key that another does not publish yet, Clients that fetch the JWKS from the other one reject the tokens.

3. **Switch.** Make the new key the `SigningKeyPath` and move the old one to `AdditionalKeyPaths`. A file with only the public key is enough for the old one:

   ```sh
   openssl pkey -in signing-key-2026-05.pem -pubout -out signing-key-2026-05.pub.pem
   ```

4. **Wait** at least `KeyReloadInterval` plus the longest lifetime of a token the old key signed, so all of them have expired: `IdTokenLifetime` (default 5 minutes), and, if any API receives JWT Access Tokens, the longest **Maximum JWT Access Token lifetime** of those APIs (default 15 minutes, at most 1 day).

5. **Remove** the old key from `AdditionalKeyPaths`.

Each change is recorded in the audit log as `system.signing-keys-changed` and logged as event 9002.

Clients that cache the JWKS for longer than an hour, or verify ID Tokens later than `IdTokenLifetime` after they were issued, may reject tokens after step 5. So may APIs that check JWT Access Tokens, if step 4 was shorter than their maximum lifetime.

### Compromised key

1. Create a new key and make it the `SigningKeyPath`.
2. Remove the compromised key from both `SigningKeyPath` and `AdditionalKeyPaths` at once; skip the waiting periods.
3. ID Tokens and JWT Access Tokens signed with the compromised key fail verification as soon as Clients and APIs refresh the JWKS, within at most one hour. Tell the operators of Clients and APIs that may still accept them in the meantime. A forged JWT Access Token is not stored at Authora, so APIs that also introspect tokens reject it at once.
4. If forged ID Tokens may have been accepted, sign all Users out: **Users** → User → **Sign out everywhere**, or `POST /api/users/{id}/revoke-sessions` for each User.

### Lost key

Create a new key and configure it as `SigningKeyPath`. ID Tokens signed with the old key can no longer be verified once Clients refresh the JWKS. That only affects sign-ins of the last few minutes; no data is lost.

## Related

- [OpenID Connect reference: signing keys](../reference/openid-connect.md#signing-keys-and-jwks)
- [Configuration: `Authora:Oidc`](../reference/configuration.md#openid-connect)
