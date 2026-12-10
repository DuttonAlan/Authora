# Allow self-registration

This guide shows how to let people create their own account on the sign-in page, and how to make new accounts wait until an administrator approves them.

You need the Permission `registration.update` (to look only: `registration.read`). Only an administrator can give the first one to a Role, because it decides who can get an account. To approve accounts you need `users.manage-access`, to reject them `users.delete`.

Registration needs [email delivery](deploy-to-production.md#email): the account is only created once the person opens the link sent to their address.

## Turn it on

Open **Security** → **Registration** in the admin interface and turn on **Let people create an account**.

The sign-in page now shows **Create an account**. The person enters their email address and name and gets an email:

- **A new address** gets a link to `/account/register/confirm`. Opening it shows a form; with passwords on in the [sign-in policy](configure-sign-in.md), the person chooses one there. Submitting it creates the account with a verified email address and signs them in. A second step is asked for or set up as the sign-in policy requires.
- **An address that has an account** gets an email that says so, with links to sign in and to **Forgot password?**. No account is created.

The page shows the same message in both cases, so nobody learns from it which addresses have an account.

If the person came from an application (the sign-in page was opened by an authorization request), they continue to that application once the account is created. Otherwise they land on their account page.

Good to know:

- No User exists until the link is used, so unconfirmed registrations do not fill the list of Users and cannot block an address for its owner. They expire after `Authora:Registration:LinkLifetime` (24 hours) and are deleted by the cleanup.
- With passwords off, the person confirms without one and signs in later with a code by email or a passkey. Turn on **Email and code** in the sign-in policy, otherwise someone who has not set up a passkey yet cannot sign in again.
- New accounts get no Roles or Groups. Applications that let in every signed-in User let them in too; check Roles or Groups in the application, or require approval.
- Turning registration off hides the link at once, and links already sent stop working.

## Require approval

Also turn on **Require approval by an administrator**.

Confirmed accounts are then created in the state *Awaiting approval*. The person sees that their account waits for approval, and cannot sign in: every way to sign in refuses them with the same message as a wrong password.

To decide on them:

1. Open **Directory** → **Users** and filter by **Awaiting approval**.
2. Open the User and select **Approve** (`users.manage-access`). They get an email that they can sign in now.
3. Or select **Reject and delete** (`users.delete`). The person is not told.

**Activate** and **Deactivate** do not apply to these Users, so the audit log always records an approval as `user.approved`.

## With the API

Both settings are required:

```sh
curl -X PUT https://auth.example.com/api/registration-policy \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"enabled": true, "requireApproval": true}'
```

Turning it on fails with `400` while email delivery is not configured. `GET /api/registration-policy` also returns `emailEnabled`.

List and approve waiting Users:

```sh
curl "https://auth.example.com/api/users?state=PendingApproval" -H "Authorization: Bearer $TOKEN"
curl -X POST https://auth.example.com/api/users/{id}/approve -H "Authorization: Bearer $TOKEN"
```

## Limits and records

- Each address gets at most `Authora:Registration:MaxEmailsPerHour` (3) registration emails per hour, and both pages share a rate limit per IP address (`Authora:RateLimiting:RegistrationPermitsPerMinute`, 5). See [Configuration](../reference/configuration.md#registration).
- Changes to the policy are recorded as `registration-policy.updated`, new accounts as `user.registered` (with the new User as actor) and approvals as `user.approved`. Webhooks receive them like other [audit events](../reference/audit-events.md).
- Registrations themselves and their emails are not audited, because anyone can send them without signing in. They are logged as [events 29002 – 29004](../reference/log-events.md#registration).

The OpenID Connect parameter `prompt=create`, with which an application opens the registration page directly, is not supported yet.
