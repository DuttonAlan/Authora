# Back up and restore

This guide shows what to back up, how, and how to restore Authora without bringing revoked sessions and tokens back to life.

Every change to Authora is tested with these steps: `tests/upgrade/run.sh` restores a backup of the same version and one of the previous release.

## What to back up

| What | How | Why |
|---|---|---|
| The PostgreSQL database | `pg_dump`, or continuous archiving for point-in-time recovery | Users, Clients, Roles, Scopes and the audit log. |
| The signing keys | Key files: separately from the database, e.g. in your secret store, encrypted. Automatic keys: nothing extra, they are in the database | Without them, ID Tokens cannot be signed. Never store key files with the database backup: together they would allow forging ID Tokens. Automatic keys are in the database (`auth.signing_keys`), encrypted with the Data Protection keys, so these two backups must be kept apart for the same reason. |
| The Data Protection keys | The directory of `Authora:DataProtection:KeysPath` and the certificate that encrypts it, with its password, separately from the database | The secrets of the Users' authenticator apps, and with `Authora:Oidc:KeyManagement` set to `Automatic` the private signing keys, are encrypted with these keys. A database restored without them has secrets nobody can read; Authora then replaces the signing keys with a new one, which every Client has to fetch from the JWKS. |
| The configuration | Infrastructure as code and your secret store | Connection string, Issuer, proxy and key settings. |

Losing the Data Protection keys signs every administrator out of the admin interface, which alone would be harmless, but it also makes every authenticator app unusable.

The database holds password, token and recovery code hashes and the encrypted secrets of authenticator apps, but no plain-text secrets. Still, encrypt backups and restrict access to them like access to the database itself.

## Back up the database

A daily logical backup in the custom format:

```sh
pg_dump --format=custom --file=authora-$(date +%F).dump "host=db.internal dbname=authora user=authora_backup"
```

The backup user needs read access to the schemas `identity`, `auth` and `audit`.

## Restore

1. **Stop all instances** of Authora.
2. **Restore into an empty database**, as a superuser. This deletes the current database, so back it up first if you may still need it. On a new database server, first create the database users, see [Prepare the database](deploy-to-production.md#_2-prepare-the-database).

   ```sh
   psql --dbname=postgres --command='DROP DATABASE authora WITH (FORCE)'
   psql --dbname=postgres --command='CREATE DATABASE authora OWNER authora_migrator'
   pg_restore --exit-on-error --dbname=authora authora-2026-10-14.dump
   ```

   Do not use `pg_restore --clean` on the existing database instead: if it was upgraded after the backup, the newer tables keep the old ones from being replaced, and old and new data are mixed. The backup contains the rights of the server's database user.

3. **Apply the migrations** of the version you run, if the backup is older. See [Apply database migrations and upgrade](upgrade-authora.md).
4. **Revoke what the backup brings back.** A backup also contains Sessions, Grants and tokens that were signed out or revoked after it was taken. End them all, so every User signs in again and every Client gets new tokens:

   ```sql
   TRUNCATE auth.access_tokens, auth.refresh_tokens, auth.grants, auth.authorization_codes, auth.sessions, auth.email_tokens;
   ```

   This also ends open invitations and reset links; send those invitations again.

5. **Check for changes the backup undid.** Users who were deactivated or deleted, Roles that were removed or Client Secrets that were revoked after the backup was taken are back. So are authenticator apps that were removed or reset, and recovery codes that were used or replaced. Use the audit events of that period, if you still have them in your log system, and repeat those changes.
6. **Start Authora** and check `GET /health`.
