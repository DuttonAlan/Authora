# Choose how Users sign in

This guide shows how to choose the ways Users sign in to every application: with a password, with a code by email, with a passkey, or with several of them, and when they need a second step.

You need the Permission `sign-in-policy.update` (to look only: `sign-in-policy.read`). Only an administrator can give the first one to a Role, because it decides how everyone signs in.

## Pick the settings

Open **Security** → **Sign-in** in the admin interface.

| Users sign in with | Turn on |
|---|---|
| Email and password (the default) | **Email and password** |
| Email and a code sent to it | **Email and code** |
| Only a passkey | **Passkey** |
| Password, then a code by email | **Email and password**, **Send a code by email after the password** |
| Password, then an app or passkey | **Email and password**, **Require a second step for everyone** |

If several ways are on, Users choose on the sign-in page. Accounts at [identity providers](add-an-external-identity-provider.md) are turned on and off on their own.

Good to know:

- Users who set up an authenticator app or a passkey still complete it after a password, a code by email or a provider. A passkey used to sign in counts as both steps, because the device also checks a PIN, fingerprint or face.
- A code by email is never multi-factor authentication: whoever controls the mailbox can also reset the password. Administrators still need an app or a passkey (`Authora:Mfa:RequireForAdministrators`).
- Codes by email need [email delivery](deploy-to-production.md#email). As the first step, they only go to verified addresses. After the password, they also go to unverified ones and verify them.

## Switch to passkeys only

1. Turn on **Passkey** and leave the other ways on. From now on, new passkeys work without an email address.
2. Ask Users to add a passkey under **Security** → **Passkeys**, or to sign in once with the one they have. Passkeys added earlier may only work as a second step; signing in with one shows that it works.
3. Turn off the other ways. Before saving, Authora tells you how many Users would have no way to sign in.

Authora refuses settings with which you could not sign in yourself.

## Let a User back in who lost their passkey

1. Open the User → **Two-step verification** → **Reset two-step verification**, or remove only the lost passkey (`users.reset-mfa`).
2. If **Way to sign in** now shows *None*, select **Send setup link** (`users.create`). The link signs them in once, and they add a new passkey.

New Users get the same kind of link as their invitation.

If no administrator can sign in, use [`recover-admin`](require-multi-factor-authentication.md#recover-the-only-administrator) on the server. It also turns password sign-in on, and the code by email after it off, for everyone. Check the settings afterwards.

## With the API

All settings are required:

```sh
curl -X PUT https://auth.example.com/api/sign-in-policy \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"passwordEnabled": true, "emailCodeEnabled": false, "passkeyEnabled": true, "requireMfa": false, "emailCodeAfterPassword": false}'
```

`POST /api/sign-in-policy/preview` with the same body only counts the Users who could not sign in.

Changes apply from the next sign-in on, and Sessions stay. With `requireMfa`, applications also get no new tokens for a sign-in without a second factor. Every change is recorded as `sign-in-policy.updated`.
