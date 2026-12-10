# Log events

Authora writes structured logs through the standard .NET logging. Every message has a stable **Event Id**, so you can alert on it. Codes, tokens, Secrets, passwords, key material and nonces are never logged; objects appear only by Id.

## Ranges

| Range | Area |
|---|---|
| 1001 – 1015 | Users (1009: an administrator sent a password reset link; 1010 – 1013: email verification, see below; 1014: an administrator reset multi-factor authentication, 1015: an administrator was recovered on the server, see below) |
| 2001 – 2005 | Roles |
| 3001 – 3003 | Scopes |
| 4001 – 4025 | Clients |
| 5001 – 5036 | Sign-in, sign-out (also at the request of a Client), lockout, Sessions, password changes by the User (5011: the notification email could not be sent), password reset by email (5012 – 5016, see below), email verification (5017 – 5018 and 5025 – 5026, see below), second factor and step-up (5019 – 5024, see below), a first password set by a User who had none (5027), name and Email changes by the User (5028 – 5031, see below), codes to sign in by email (5034 – 5035) and setup links used without a password (5036) |
| 6001 – 6024 | Codes, Grants (6002, 6003 and 6014 name the audience of the Access Token), refreshes, reuse detection, revocation, Client authentication, rejected authorization and logout requests, `resource` values rejected with `invalid_target` (6020), codes of ended Sessions, Grants of codes whose Consent was revoked meanwhile (6016), required multi-factor authentication and `acr_values` (6017 – 6019 and 6024, see below), pushed authorization requests (6021 – 6023, see below) |
| 7001 – 7009 | Seeding at startup |
| 8001 – 8014 | Cleanup of expired data (including email tokens and, as 8005 – 8008, pending sign-ins, passkey challenges, pushed authorization requests and the records of used DPoP proofs) and audit events; 8009: a run skipped because another instance is running it, see below; 8010: removed signing keys deleted after `Authora:Cleanup:AuditRetention`; 8011: delivered and given-up webhook deliveries deleted after the same retention; 8012: known browsers deleted 180 days after the last sign-in; 8013: expired codes to sign in; 8014: expired self-registrations and the records of registration emails after an hour |
| 9001 – 9005 | Signing keys from key files |
| 10001 – 10007 | Groups |
| 11001 – 11011 | Hash chain of the audit log |
| 12001 – 12002 | Admin interface sign-in and refresh |
| 13001 | Admin API changes denied because they exceed the caller's rights |
| 14001 – 14006, 14011 – 14014, 14021 – 14035 | Email delivery; one-time tokens of email links; background delivery and background handling of reset requests (14024 – 14030) and of registrations (14031 – 14035), also while the server stops |
| 15001 – 15002 | Consents granted on the consent screen and revoked by the User or an administrator |
| 16001 – 16010 | Multi-factor authentication: authenticator app and recovery codes, see below |
| 17001 – 17009 | Passkeys, see below |
| 18001, 18011 – 18015 | Back-channel logout: Sessions ended explicitly, and the delivery of Logout Tokens, see below |
| 19001 – 19007 | External identity providers: changes through the admin API, see below |
| 20001 – 20006, 20008 – 20016, 20021 – 20022 | Sign-in, sign-up and linking through external identity providers, and the requests to them, see below |
| 21001 – 21007 | API Roles and their assignments to Users and Groups, see below |
| 22001 – 22006 | DPoP: rejected and replayed proofs, key mismatches, nonces, rejected bound tokens, see below |
| 23001 – 23005 | Branding: changed appearance, logo and background image, see below |
| 24001 | Running several instances: Data Protection keys that are not shared, see below |
| 25001 – 25006, 25011 – 25016 | Signing keys Authora manages itself, see below |
| 26001 | Metrics and traces, see below |
| 27001 – 27007, 27101, 27103 – 27106 | Webhooks: changes and test events through the admin API, and the deliveries, see below |
| 28001 – 28002 | Sign-in policy: changed through the admin API (28001) or by the command `recover-admin` (28002, warning) |
| 29001 – 29009 | Self-registration: the policy, registrations and their emails, new accounts and approvals, see below |

## Email

Addresses, content, tokens and SMTP credentials are never logged. Emails appear by their `Message-ID`, tokens by their Id.

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 14001 | Information | Email delivery is enabled through … with TLS mode … | Logged at startup. |
| 14002 | Information | Email delivery is disabled, because `Authora:Email:Host` is not set | Logged at startup. Features that send email are off. |
| 14003 | Information | The SMTP server accepted email … | The server took the email; delivery to the mailbox is up to it. |
| 14004 | Error | Email … could not be sent through …: … | The server was unreachable, its certificate was not trusted, authentication failed, it rejected the email (with the SMTP status code), or the timeout passed; the reason says which. The server's reply is not logged, because it can quote addresses. |
| 14005 | Warning | Email delivery is unencrypted (TLS mode None) | Only possible in `Development`. |
| 14006 | Warning | Closing the connection after email … failed | The server had already accepted the email, so it counts as sent. |
| 14011 | Information | Issued email token … for … to User … | A link was created; older unused links of the User for the same purpose stop working. |
| 14012 | Information | Email token … for … of User … was used | |
| 14013 | Warning | An unknown email token was presented for … | A mistyped or forged link. Many in a row suggest guessing. |
| 14014 | Warning | Email token … of User … was rejected for …: … | Expired, already used or replaced, for another purpose, or the User's address or security stamp (e.g. after a password change) changed since it was sent. Also logged when a reset link is only opened, not used. |
| 14021 | Error | The email queue is full (… emails). The email "…" is not sent | Emails sent in the background (notifications after a reset, verification links after a User was created or their Email changed) wait in memory; the mail server is too slow or unreachable. |
| 14022 | Error | The queued email "…" could not be sent: … | A background email failed and is not retried. 14004 has the details. |
| 14023 | Warning | … queued emails were not sent, because the shutdown timeout passed before the queue was empty | Queued emails are kept only in memory. A stopping server sends them first (14027), within the host's shutdown timeout (30 seconds by default). |
| 14024 | Error | The queue of password reset requests is full (… requests). The request is dropped | Requests at `/account/forgot-password` wait in memory until the background handling looks up the address and sends the link. Nothing is stored or counted for a dropped request. |
| 14025 | Error | A queued password reset request failed and is not retried | E.g. the database was unavailable. The exception has the details. |
| 14026 | Warning | … queued password reset requests were not handled, because the shutdown timeout passed before the queue was empty | Queued requests are kept only in memory. A stopping server handles them first (14028). |
| 14027 | Information | The server is stopping. Sending the … queued emails first | Logged when the server stops with emails in the queue; it accepts no new ones. |
| 14028 | Information | The server is stopping. Handling the … queued password reset requests first | Logged when the server stops with requests in the queue; it accepts no new ones. Their links are sent within the shutdown timeout. |
| 14029 | Error | The email "…" is not sent, because the server is stopping and the email queue is closed | Queued after the server began to stop. Not expected, because the server completes its requests before it closes the queue. |
| 14030 | Error | A password reset request is dropped, because the server is stopping and its queue is closed | As 14029, for a request at `/account/forgot-password`. |
| 14031 | Error | The queue of registration requests is full (… requests). The request is dropped | Registrations at `/account/register` wait in memory until the background handling looks up the address and sends the link or the notice. Nothing is stored or counted for a dropped request. |
| 14032 | Error | A queued registration request failed and is not retried | E.g. the database was unavailable. The exception has the details. |
| 14033 | Warning | … queued registration requests were not handled, because the shutdown timeout passed before the queue was empty | As 14026, for registrations. |
| 14034 | Information | The server is stopping. Handling the … queued registration requests first | As 14028, for registrations. |
| 14035 | Error | A registration request is dropped, because the server is stopping and its queue is closed | As 14030, for a request at `/account/register`. |

## Invitations

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 1016 | Information | An invitation was sent to User … | The mail server accepted the email. If it did not, 14004 has the reason. |
| 5032 | Information | User … accepted their invitation and chose a password | Their Email is verified from now on. |
| 5033 | Warning | An invitation was not accepted: … | 14013 or 14014 has the reason. |
| 5034 | Information | A code to sign in was sent to User … by email | As the first step or after the password. |
| 5035 | Warning | No code to sign in was sent to User …: … | Unknown Email (without a User), not verified, locked out, or too many codes in the last hour. |
| 5036 | Information | User … used their invitation or setup link to continue without a password | Their Email is verified from now on. |

## Password reset

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 5012 | Information | A password reset link was sent to User … | Requested at `/account/forgot-password`; logged by the background handling once the mail server accepted the email. |
| 5013 | Warning | A password reset was requested for an unknown Email | Nothing was sent. Many in a row suggest probing for accounts. |
| 5014 | Warning | No password reset link was sent to User …: … | The User cannot sign in, the address got `Authora:PasswordReset:MaxEmailsPerHour` links in the last hour, or the email could not be sent (14004 has the reason). |
| 5015 | Information | User … set a new password with a reset link | All Sessions and tokens of the User were revoked, a lockout ended. |
| 5016 | Warning | A password reset link was not accepted: … | 14013 or 14014 has the reason. |
| 1009 | Information | A password reset link was sent to User … at the request of an administrator | `POST /api/users/{id}/password-reset`. |

## Registration

Registrations and their emails are only logged, never audited: anyone can send them without signing in. Neither addresses nor tokens are logged. See [Allow self-registration](../how-to/allow-self-registration.md).

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 29001 | Information | The registration policy was changed: … | Through the admin API; also recorded as `registration-policy.updated`. |
| 29002 | Information | Sent a link to confirm registration request …, valid until … | Logged by the background handling once the mail server accepted the email. |
| 29003 | Information | A registration was requested for the Email of User … | The address has an account, so it got the notice "You already have an account" instead of a link. Many in a row for one User suggest someone probing for accounts. |
| 29004 | Warning | A registration email was not sent: … | The address got `Authora:Registration:MaxEmailsPerHour` emails in the last hour, or the email could not be sent (14004 has the reason). |
| 29005 | Information | User … registered themselves (waiting for approval: …) | The link was used and the account created; also recorded as `user.registered`. |
| 29006 | Warning | A registration link was rejected: … | Unknown, expired or used link, or an account with the address was created meanwhile. |
| 29007 | Information | User … was approved | Through the admin API; also recorded as `user.approved`. |
| 29008 | Warning | The email that tells User … about the approval was not queued, because the email queue is full | The approval stands; tell the User yourself. |
| 29009 | Information | A registration request was not stored, because registration was turned off meanwhile | It waited in the queue while registration was turned off, or email delivery stopped. |

## Email verification

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 1010 | Information | An email verification link was sent to User … at the request of an administrator | `POST /api/users/{id}/email-verification`; logged once the mail server accepted the email. |
| 1011 | Information | An email verification link for User … was queued | The User was created or their Email changed. A delivery failure is logged later as 14022. |
| 1012 | Warning | No email verification link was sent to User …, because the email queue is full | 14021 has the details. An administrator can send the link again. |
| 1013 | Information | The Email of User … was marked as verified by an administrator | `POST /api/users/{id}/email-verified`. |
| 5017 | Information | User … confirmed their Email with a verification link | `email_verified` is `true` from now on. |
| 5018 | Warning | An email verification link was not accepted: … | 14013 or 14014 has the reason. |
| 5025 | Information | User … asked for a new email verification link, which was sent | At `/account/email-verification`; logged once the mail server accepted the email. |
| 5026 | Warning | No email verification link was sent to User … at their request: … | Too many links in the last hour (`Authora:EmailVerification:MaxEmailsPerHour`), also for the link after an Email change at `/account/email`, or the email could not be sent (14004 has the reason). |
| 5027 | Information | User …, who had no password, set one in Session … | E.g. after signing up through an identity provider; all other Sessions ended. |
| 5028 | Information | User … changed their name | At `/account`. |
| 5029 | Information | User … changed their Email in Session … | At `/account/email`. A new address is not verified until the User opens the link sent to it. |
| 5030 | Warning | Email change of User … failed: … | Wrong current password, locked out, or the address is used by another User. |
| 5031 | Warning | The notice of the Email change of User … to the old address was not queued, because the email queue is full | The Email is changed either way. |

## Second factor and step-up

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 5019 | Information | User … entered the correct password; sign-in … waits for a second factor | A pending sign-in started; no Session yet. |
| 5020 | Warning | Second factor … of User … was wrong in sign-in … | Counts towards the lockout like a wrong password. Many in a row suggest that someone knows the password. |
| 5021 | Information | Pending sign-in … was not completed: … | It was already completed, expired, its User cannot sign in or has a new security stamp, no factor is left, or the Session of a step-up ended. The User signs in again. |
| 5022 | Information | User … started a step-up … of Session … | At `/account/step-up`. |
| 5023 | Information | User … completed … for Session …, which got a new token | The step-up is complete. |
| 5024 | Information | User … must set up a second factor … | `Authora:Mfa:RequireForAdministrators` is on and the User holds a Permission, or the sign-in policy requires a second step for everyone. The User is sent to set up an authenticator app. |
| 6017 | Information | Authorization request of Client … requires multi-factor authentication, which the Session of User … lacks: … | `StepUp` or `Enrollment`: the Client or the admin Scope requires a second factor. |
| 6018 | Information | Authorization request of Client … asks for acr …, so User … is asked for another factor | `acr_values` asks for a level the User can reach with a factor the Session lacks. |
| 6019 | Information | Authorization Code … was rejected, because Client … requires multi-factor authentication … | The code was issued before *Require MFA* was turned on for the Client. |
| 6024 | Information | Grant … was revoked, because Client … requires multi-factor authentication and the User signed in without it | A Refresh Token of a Grant issued before *Require MFA* was turned on for the Client, answered with `invalid_grant`. The User signs in again with a second factor. |
| 8005 | Information | Deleted … pending sign-ins that expired before … | Written by the cleanup, without the retention. |
| 8006 | Information | Deleted … passkey challenges that expired before … | Written by the cleanup, without the retention. |

## Pushed authorization requests

See [Pushed authorization requests](oauth-endpoints.md#pushed-authorization-requests).

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 6021 | Information | Pushed authorization request … of Client … was stored. Its request_uri expires at … | `POST /oauth/par` succeeded. |
| 6022 | Information | Pushed authorization request of Client … was rejected: … | `POST /oauth/par` answered with the error, e.g. `invalid_scope`. A failed Client authentication is 6007. |
| 6023 | Information | Authorization request of Client … was rejected, because its request_uri … | The reference is unknown, expired, already used (also when two tabs complete the same request) or belongs to another Client. Shown to the User as an error page. |
| 8007 | Information | Deleted … pushed authorization requests that expired before … or were used | Written by the cleanup, without the retention. |

## Multi-factor authentication

Codes, recovery codes and secrets are never logged.

| Id | Level | Message | Meaning |
|---|---|---|---|
| 16001 | Information | User … started to set up an authenticator app | At `/account/security/authenticator`; not a second factor until confirmed. |
| 16002 | Information | User … set up an authenticator app and got … recovery codes | From now on the User enters a code after the password. |
| 16003 | Information | User … entered a valid code of their authenticator app | In the second step of a sign-in or step-up, or to remove the app. |
| 16004 | Warning | A code of User … was rejected: … | Wrong code, code already used (a replay), wrong or already used recovery code, no app set up, or the secret cannot be decrypted. Counts towards the lockout. |
| 16005 | Warning | User … used a recovery code; … left | The User may have lost their phone, or someone else has the codes. |
| 16006 | Information | User … generated new recovery codes | The previous codes no longer work. |
| 16007 | Information | User … removed their authenticator app in Session … | All other Sessions and all tokens of the User were revoked. |
| 16008 | Warning | Removing the authenticator app of User … failed: … | Wrong code, or the User is locked out. |
| 16009 | Error | The authenticator secret of User … cannot be decrypted | The Data Protection key ring was lost or replaced, see [Persist Data Protection keys](../how-to/persist-data-protection-keys.md). The User can only sign in with a recovery code or after a reset. |
| 16010 | Information | User … must complete a second factor in Session … before generating new recovery codes | The Session was signed in with the password alone, e.g. before the app was set up; the User is sent to the step-up. |
| 1015 | Warning | Administrator … was recovered with the command recover-admin | Printed by the command itself, not by the running server. The audit event is `system.administrator-recovered`; if nobody of you ran the command, treat the server as compromised. |
| 1014 | Information | The multi-factor authentication of User … was reset by an administrator | `DELETE /api/users/{id}/mfa`. All Sessions and tokens of the User were revoked. |

## Passkeys

Challenges, public keys and responses are never logged, only the Ids of passkeys.

| Id | Level | Message | Meaning |
|---|---|---|---|
| 17001 | Information | User … registered passkey … | At `/account/security/passkeys`. From now on the User can use it after the password. |
| 17002 | Warning | Registering a passkey for User … failed: … | Malformed response, unknown, used or expired challenge, wrong origin, already registered, or too many passkeys. |
| 17003 | Information | User … renamed passkey … | |
| 17004 | Information | User … removed passkey … in Session … | All other Sessions and all tokens of the User were revoked. |
| 17005 | Information | User … verified with passkey … | In the second step of a sign-in or step-up. |
| 17006 | Warning | A passkey response of User … was rejected: … | Malformed response, unknown, used or expired challenge (e.g. a replay), not a passkey of the User, wrong signature or origin. Counts towards the lockout. |
| 17007 | Warning | The signature counter of passkey … of User … did not increase … | The authenticator may have been cloned. The response is rejected; the passkey stays registered until the User or an administrator removes it. |
| 17008 | Information | Passkey … of User … was removed by an administrator | `DELETE /api/users/{id}/passkeys/{passkeyId}`. All Sessions and tokens of the User were revoked. |
| 17009 | Information | User … must complete a second factor in Session … before changing their second factors | Adding, renaming or removing a passkey, or setting up an authenticator app. The Session was signed in with the password alone, e.g. before the User had a second factor; the User is sent to the step-up. |

## Back-channel logout

See [Back-channel logout](openid-connect.md#back-channel-logout).

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 18001 | Information | Revoked … Sessions of User … and … Grants approved in them; queued … back-channel logout notifications | A sign-out, a password change or reset, removing a second factor, or an administrator ended Sessions. Written once per change, also without Clients to notify. |
| 18011 | Information | Sent the Logout Token of notification … for User … to Client … | The Client answered with `2xx`. |
| 18012 | Warning | Sending the Logout Token of notification … to Client … failed in attempt …: … Retried at … | Status code, network error or timeout; retried with a growing delay. |
| 18013 | Warning | Gave up sending the Logout Token of notification … for User … to Client … after … attempts | After `Authora:BackchannelLogout:MaxAttempts`; or without sending, once older than `MaxAge` or for an HTTP URI while `AllowHttp` is off. Also recorded as `client.backchannel-logout-failed`. The Client may still consider the User signed in. |
| 18014 | Information | Dropped notification …, because Client … no longer has a Back-Channel Logout URI | The URI was removed after the Session ended. |
| 18015 | Error | Sending back-channel logout notifications failed | E.g. the database was unavailable; retried with the next run. |

## External identity providers

See [Add an external identity provider](../how-to/add-an-external-identity-provider.md). Codes, tokens, Client Secrets, `state`, `nonce` and the Subject at the provider are never logged.

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 19001 | Information | Identity provider … (…) was created for Issuer … | `POST /api/identity-providers`. |
| 19002 | Information | Identity provider … (…) was updated | |
| 19003 | Warning | Identity provider … (…) was deleted | |
| 19004 | Information | Identity provider … (…) was enabled | |
| 19005 | Warning | Identity provider … (…) was disabled | |
| 19006 | Information | The Client Secret of identity provider … was set / removed | |
| 19007 | Warning | The Issuer … was rejected: … | The discovery document could not be fetched or used when a provider was saved; the API answered `400`. |
| 20001 | Information | A sign-in through identity provider … started | The User was sent to the provider. |
| 20002 | Information | User … started linking an account at identity provider … | |
| 20003 | Warning | A sign-in through identity provider … could not start: … | The discovery document could not be fetched; the User saw that the provider cannot be reached. |
| 20004 | Information | User … signed in through identity provider … with Session … | |
| 20005 | Information | User … signed in through identity provider … and must complete a second factor … | |
| 20006 | Warning | A sign-in through identity provider … failed: … | The reason, as in `account.external-sign-in-failed`: e.g. wrong `state`, an error of the provider, an invalid ID Token, a disabled provider, a User who cannot sign in. |
| 20008 | Information | User … linked identity … at identity provider … | |
| 20009 | Information | User … removed identity … at identity provider … | |
| 20010 | Information | User … must set up a second factor after signing in through an identity provider | `Authora:Mfa:RequireForAdministrators`. |
| 20011 | Information | An account at identity provider … that is not linked has the Email of User …, who must sign in to link it | Nothing is linked until that User signs in with their existing methods. |
| 20012 | Information | An account at identity provider … that is not linked cannot sign in: … | Sign-up is turned off, the provider reported no verified Email, or the domain is not allowed. |
| 20013 | Information | User … was created on their first sign-in through identity provider …, with identity … | Sign-up, see `user.provisioned`. |
| 20014 | Warning | A pending link of an account at identity provider … was not completed: … | E.g. the browser signed in to another User, or the provider was disabled meanwhile. |
| 20015 | Information | User … cannot remove identity …: it is their last way to sign in | The User has no password. |
| 20016 | Information | An administrator removed identity … of User … at identity provider … | |
| 20021 | Warning | The discovery document or the key set of Issuer … could not be fetched or read | With the exception. Network, TLS, timeout or an invalid document. |
| 20022 | Warning | The token endpoint of Issuer … could not be reached | With the exception. |

## API Roles

See [API Roles](admin-api.md#api-roles). Each event names the API Role, its API (`ClientId`) and, for assignments, the User or Group.

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 21001 | Information | API Role … (…) of API … was created | `POST /api/clients/{id}/api-roles`. |
| 21002 | Information | API Role … (…) of API … was updated | |
| 21003 | Warning | API Role … (…) of API … was deleted with its assignments | Users and Groups lose it; deleting the API deletes its API Roles without this event. |
| 21004 | Information | API Role … (…) of API … was assigned to User … | |
| 21005 | Information | API Role … (…) of API … was removed from User … | |
| 21006 | Information | API Role … (…) of API … was assigned to Group … (…) | |
| 21007 | Information | API Role … (…) of API … was removed from Group … (…) | |

## DPoP

See [DPoP](oauth-endpoints.md#dpop). Keys appear only as their JWK Thumbprint, which is public; proofs and nonces are never logged.

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 22001 | Information | A DPoP proof for Client … at … was rejected: … | The reason, e.g. a wrong `htu`, an `iat` outside `Authora:Dpop:ProofLifetime` or an invalid signature. Answered with `invalid_dpop_proof`. |
| 22002 | Warning | A DPoP proof of key … for Client … at … was used again and rejected | A replay, also from another instance; also the audit event `oauth.dpop-proof-replayed`. |
| 22003 | Warning | The DPoP proof of Client … was signed by key …, but the … is bound to key … | An Authorization Code, Refresh Token or Access Token was used without a proof of its key, possibly after it was stolen. |
| 22004 | Information | The DPoP proof for Client … at … had no valid nonce | Only with `Authora:Dpop:RequireNonce`; the Client gets a new nonce and retries. |
| 22005 | Information | Access Token … of Client … was rejected: … | A bound token sent as `Bearer`, or a Bearer token sent with the `DPoP` scheme, at UserInfo or the admin API. |
| 22006 | Information | Token request of Client … was rejected, because the Client requires DPoP and sent no proof | The Client has `requiresDpop`. |
| 8008 | Information | Deleted … records of used DPoP proofs that expired before … | Written by the cleanup, without the retention. |

## Branding

See [Customize the sign-in pages](../how-to/customize-the-sign-in-pages.md). Also recorded as audit events `branding.*`.

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 23001 | Information | The Branding was changed: product name …, accent color … | `PUT /api/branding`. |
| 23002 | Information | A logo (…, … bytes) was set for the Branding | `PUT /api/branding/logo`. |
| 23003 | Information | The logo of the Branding was removed | `DELETE /api/branding/logo`. |
| 23004 | Information | A background image (…, … bytes) was set for the Branding | `PUT /api/branding/background`. |
| 23005 | Information | The background image of the Branding was removed | `DELETE /api/branding/background`. |

## Email templates

See [Customize the emails](../how-to/customize-the-emails.md). The texts themselves are only in the audit events `email-template.*`.

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 30001 | Information | The texts of the email … were changed | `PUT /api/email-templates/{type}`; also recorded as `email-template.updated`. |
| 30002 | Information | The texts of the email … were reset to the built-in ones | `DELETE /api/email-templates/{type}`; also recorded as `email-template.reset`. |
| 30003 | Information | A test of the email … was sent to User … | `POST /api/email-templates/{type}/test`. Not audited. A failure is logged by the mail delivery (14xxx). |

## Several instances

See [Run several instances](../how-to/run-several-instances.md).

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 24001 | Warning | 'Authora:DataProtection:KeysPath' is not set … | Logged at startup outside `Development`. The Data Protection keys are kept in the home directory of this instance, so other instances cannot read its antiforgery tokens, cookies and DPoP nonces. A single instance works if the directory survives restarts. |
| 8009 | Information | The cleanup of expired data was skipped, because another instance is running it | Expected with several instances: one cleans up at a time. |

## Automatic signing keys

With `Authora:Oidc:KeyManagement` set to `Automatic`, see [Rotate signing keys](../how-to/rotate-signing-keys.md#let-authora-rotate-keys). The changes (25001 – 25006) are logged by the instance that made them, the others (25011 – 25016) by every instance.

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 25001 | Information | Generated signing key …, which signs from … (…) | A next key, the first key, or a key that replaces a revoked or unreadable one. The reason is `Scheduled`, `Manual`, `Revoked` or `Recovery`. |
| 25002 | Information | Signing key … signs from now on (…) | A promotion was recorded, or a key replaced a revoked or unreadable one. |
| 25003 | Information | Signing key … was retired; it stays published until … | |
| 25004 | Information | Signing key … was removed from the JWKS and its private key deleted | After `RetainFor`. |
| 25005 | Warning | Signing key … was revoked and removed from the JWKS | `POST /api/signing-keys/{id}/revoke`. |
| 25006 | Error | The active signing key … cannot be decrypted …, so a new key signs from now on | The Data Protection keys were lost, or the instances use different ones. Clients must fetch the JWKS again. |
| 25011 | Information | Tokens are signed with key … | Logged when an instance starts using a key, or the number of published keys changes. |
| 25012 | Error | The private key of signing key … cannot be decrypted with the Data Protection keys of this instance | The instance cannot sign tokens; health check `signing-keys` is `Unhealthy`. Logged once per key. |
| 25013 | Error | The signing keys could not be loaded from the database | E.g. the database is unavailable; the previous keys stay in use, health check `signing-keys` is `Degraded`. |
| 25014 | Error | The maintenance of the signing keys failed | Retried with the next run; health check `signing-keys` is `Degraded`. |
| 25015 | Debug | The maintenance of the signing keys was skipped, because another instance holds the lock | Expected with several instances. |
| 25016 | Error | The key files of 'Authora:Oidc:AdditionalKeyPaths' could not be loaded | The previously loaded files stay published; health check `signing-keys` is `Degraded` until a load of the files succeeds. |

## Metrics and traces

See [Metrics and traces](telemetry.md).

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 26001 | Warning | The value of the gauge … could not be read from the database | `authora.sessions.active` or `authora.audit.unsealed_events`, e.g. while the database is unavailable. The gauge reports nothing until a later read succeeds. Only when metrics are exported. |

## Webhooks

See [Stream audit events](../how-to/stream-audit-events.md). The log never contains the URL, the secret or the body of a message, only the Ids and the result. Event Id 27102 is not used.

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 27001 | Information | Webhook … created. | `POST /api/webhooks`. Audited as `webhook.created`. |
| 27002 | Information | Webhook … updated. | `PUT /api/webhooks/{id}`. |
| 27003 | Information | Webhook … enabled. | `POST /api/webhooks/{id}/enable`. |
| 27004 | Information | Webhook … disabled: … | `POST /api/webhooks/{id}/disable` (`Manual`) or the automatic disabling, see 27106. |
| 27005 | Information | The secret of webhook … was rotated. | `POST /api/webhooks/{id}/rotate-secret`. |
| 27006 | Information | Webhook … deleted. | `DELETE /api/webhooks/{id}`. |
| 27007 | Information | Test event sent to webhook …: … | `POST /api/webhooks/{id}/test`, with the result. |
| 27101 | Error | A run of the webhook delivery failed; it is retried with the next run. | The database was unavailable or a run threw an exception. The claimed deliveries are taken over again later. |
| 27103 | Debug | Delivered audit event … to webhook … with HTTP … | A successful delivery. |
| 27104 | Warning | Delivery of audit event … to webhook … failed, attempt …: … Retried at …. | An attempt failed; the delivery is retried. |
| 27105 | Warning | Delivery of audit event … to webhook … given up after … attempts: … | Authora stops trying this delivery. |
| 27106 | Warning | Webhook … disabled by the delivery: … | The endpoint answered `410 Gone` (`Gone`), or too many deliveries were given up in a row (`TooManyFailures`). |

## Events worth alerting on

| Event Id | Level | Message (shortened) | Meaning |
|---|---|---|---|
| 5004 | Warning | User … was locked out … | Possible password guessing. |
| 5020 | Warning | Second factor … of User … was wrong … | The password was correct; someone may know it. |
| 16005 | Warning | User … used a recovery code … | Unexpected for the User if they still have their phone. |
| 16009 | Error | The authenticator secret of User … cannot be decrypted | The Data Protection key ring is missing; Users with an authenticator app cannot sign in with it. |
| 17006 | Warning | A passkey response of User … was rejected … | The password was correct; the response was replayed, came from another site, or was signed by another key. |
| 17007 | Warning | The signature counter of passkey … did not increase … | The authenticator may have been cloned; the sign-in was rejected. |
| 27106 | Warning | Webhook … disabled by the delivery: … | An endpoint went away or keeps failing; its events are no longer sent until someone enables it again. |
| 6004 | Warning | Authorization Code … was used more than once | Possible code theft; the Grant was revoked. |
| 6005 | Warning | Refresh Token … was used more than once | Possible token theft; the Grant was revoked. |
| 6006 | Warning | Client … presented a code or token that was issued to Client … | A Client used another Client's token. |
| 6007 | Warning | Authentication of Client … failed | Wrong or expired Client Secret. |
| 22002 | Warning | A DPoP proof of key … was used again | A captured request was replayed. |
| 22003 | Warning | The DPoP proof of Client … was signed by key …, but the … is bound to key … | A bound code or token was used without its key; possible token theft. |
| 7006 | Warning | No administrator who can sign in exists | Nobody can manage Authora. |
| 7007 | Warning | … a bootstrap password is still configured | Remove `Authora:Bootstrap:Administrator:Password`. |
| 7009 | Warning | The Client of the admin interface was not created | The Issuer gives an invalid Redirect URI; the admin interface cannot be used. |
| 8002 | Error | The cleanup of expired data failed | Retried with the next run. |
| 18013 | Warning | Gave up sending the Logout Token … | A Client was not told that a User signed out. Check that its Back-Channel Logout URI is reachable from Authora. |
| 18015 | Error | Sending back-channel logout notifications failed | Retried with the next run. |
| 20006 | Warning | A sign-in through identity provider … failed: … | Many in a row with an invalid ID Token or wrong `state` suggest an attack; with "cannot be decrypted", the Data Protection key ring is missing. |
| 20021 | Warning | The discovery document or the key set of Issuer … could not be fetched | Users cannot sign in through the provider. |
| 9003 | Error | The changed key files could not be loaded | The previous keys stay in use; health check `signing-keys` is `Degraded`. |
| 9004 | Warning | The signing key file … can be read or written by other users | Restrict the file to the user that runs Authora. |
| 25006, 25012 | Error | … signing key … cannot be decrypted … | The Data Protection key ring is missing or differs between instances. |
| 25005 | Warning | Signing key … was revoked | Expected only after a key was compromised. |
| 25013, 25014 | Error | The signing keys could not be loaded / The maintenance of the signing keys failed | Retried with the next run; a rotation may be stuck. |
| 14004 | Error | Email … could not be sent through … | The email did not reach the User. Check the SMTP settings and the server. |
| 14021 | Error | The email queue is full | Notifications are dropped until the mail server catches up. |
| 14024 | Error | The queue of password reset requests is full | Requests at `/account/forgot-password` are dropped until the background handling catches up. |
| 14025 | Error | A queued password reset request failed | E.g. the database was unavailable; the User asks again. |
| 14023, 14026 | Warning | … queued emails / password reset requests were not sent / handled … | A server stopped before its queue was empty; give it more time to stop. |
| 14031, 14032 | Error | The queue of registration requests is full / A queued registration request failed | Registrations are dropped; the person registers again. |
| 24001 | Warning | 'Authora:DataProtection:KeysPath' is not set … | With several instances, sign-in forms and admin cookies fail across instances. |
| 13001 | Warning | User … was denied a change of … | A User tried to give out or act on more rights than they hold, see [Admin API](admin-api.md#nobody-grants-more-than-they-hold). Possibly a compromised account. |
| 11002 | Error | Sealing the audit events failed | Retried with the next run. |
| 11011 | Critical | The audit chain is broken at Sequence … | The audit log was changed in the database. |

## Events to keep

| Event Id | Level | Message (shortened) | Why |
|---|---|---|---|
| 11001 | Information | Sealed … audit events. Checkpoint: the audit chain ends at Sequence … with hash … | Checkpoints to verify the audit log against. Keep them outside Authora's database. |
| 8004 | Information | The hash chain of the audit log starts at Sequence … | Written only by the cleanup; compare with `system.audit-chain-truncated` events. |
| 9001, 9002 | Information, Warning | ID Tokens are signed with key … | Which key signs, after startup and after each change. |
| 25001 – 25005, 25011 | Information, Warning | Generated / signs from now on / retired / removed / revoked, Tokens are signed with key … | The lifecycle of automatic signing keys. The audit log records it too. |
| 7004, 7005, 7008 | Warning, Information | Created the first administrator / a Client | Changes made by the seeding at startup. |

## Log level

`appsettings.json` sets `Information` as the default level, and `Warning` for `Microsoft.AspNetCore`. At `Information`, Entity Framework Core also logs its SQL commands (without parameter values). To reduce the volume:

```sh
Logging__LogLevel__Microsoft.EntityFrameworkCore=Warning
```
