// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Audit;

/// <summary>
///     The Types of all audit events. The part before the dot is the area, so events can be searched by
///     prefix, e.g. <c>user.</c>.
/// </summary>
public static class AuditEventTypes
{
    /// <summary>
    ///     Sign-in and sign-out.
    /// </summary>
    public static class Account
    {
        /// <summary>
        ///     A User signed in (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>), or a sign-in failed
        ///     (<see cref="Domain.Enums.AuditOutcome.Failed"/>, with the reason in the Details).
        /// </summary>
        public const string SignIn = "account.sign-in";

        /// <summary>
        ///     The password of a User was correct, but the User enrolled a second factor, so the sign-in waits for it.
        ///     Also recorded when a signed-in User starts a step-up of their Session. The Details name the pending
        ///     sign-in. A wrong second factor is recorded as a failed <see cref="SignIn"/> or <see cref="StepUp"/>.
        /// </summary>
        public const string SignInPending = "account.sign-in-pending";

        /// <summary>
        ///     A code to sign in was requested, as the first step or after the password, and sent by email; failed with
        ///     the reason if none was sent. An unknown Email is not recorded.
        /// </summary>
        public const string SignInCodeRequested = "account.sign-in-code-requested";

        /// <summary>
        ///     A signed-in User completed an additional factor for their Session (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>;
        ///     the Session got a new token), or the step-up failed (<see cref="Domain.Enums.AuditOutcome.Failed"/>,
        ///     with the reason in the Details).
        /// </summary>
        public const string StepUp = "account.step-up";

        /// <summary>
        ///     A User was locked out after too many failed sign-ins.
        /// </summary>
        public const string LockedOut = "account.locked-out";

        /// <summary>
        ///     A User signed out.
        /// </summary>
        public const string SignedOut = "account.signed-out";

        /// <summary>
        ///     A User signed out at the request of a Client (RP-initiated logout). The Details name the Client and
        ///     whether the User confirmed it or an <c>id_token_hint</c> of the Session was sent.
        /// </summary>
        public const string SignedOutByClient = "account.signed-out-by-client";

        /// <summary>
        ///     A User changed their own password (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>; all other Sessions
        ///     and all tokens of the User were revoked), or the change failed
        ///     (<see cref="Domain.Enums.AuditOutcome.Failed"/>, with the reason in the Details).
        /// </summary>
        public const string PasswordChanged = "account.password-changed";

        /// <summary>
        ///     Someone asked for a password reset link on the sign-in page. Succeeded: a link was sent to the User.
        ///     Failed: no link was sent, with the reason in the Details, e.g. an unknown address (then without a
        ///     Target; the address is not recorded) or too many links for the address.
        /// </summary>
        public const string PasswordResetRequested = "account.password-reset-requested";

        /// <summary>
        ///     A User set a new password with a reset link (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>; all
        ///     Sessions and tokens of the User were revoked and a lockout ended), or the link was not accepted
        ///     (<see cref="Domain.Enums.AuditOutcome.Failed"/>, with the reason in the Details).
        /// </summary>
        public const string PasswordReset = "account.password-reset";

        /// <summary>
        ///     An invited User chose their password, which also verified their Email
        ///     (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>), or the link was not accepted
        ///     (<see cref="Domain.Enums.AuditOutcome.Failed"/>, with the reason in the Details).
        /// </summary>
        public const string InvitationAccepted = "account.invitation-accepted";

        /// <summary>
        ///     A User confirmed their Email with a verification link (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>),
        ///     or the link was not accepted (<see cref="Domain.Enums.AuditOutcome.Failed"/>, with the reason in the
        ///     Details).
        /// </summary>
        public const string EmailVerified = "account.email-verified";

        /// <summary>
        ///     A User changed their own First or Last Name; the Details name the changed fields.
        /// </summary>
        public const string ProfileUpdated = "account.profile-updated";

        /// <summary>
        ///     A User changed their own Email after entering their password (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>;
        ///     a new address is not verified), or the change failed (<see cref="Domain.Enums.AuditOutcome.Failed"/>, with
        ///     the reason in the Details). The addresses are not recorded.
        /// </summary>
        public const string EmailChanged = "account.email-changed";

        /// <summary>
        ///     A signed-in User asked for a new link to confirm their Email. Succeeded: a link was sent, with its expiry
        ///     in the Details. Failed: no link was sent, with the reason in the Details, e.g. too many links in the last
        ///     hour or the email could not be sent. The confirmation itself is <see cref="EmailVerified"/>.
        /// </summary>
        public const string EmailVerificationRequested = "account.email-verification-requested";

        /// <summary>
        ///     A sign-in or a link through an external identity provider failed before a User was signed in, e.g. a
        ///     wrong <c>state</c>, an error of the provider, an invalid ID Token, an account that is not linked, or a
        ///     User who cannot sign in. Recorded with <see cref="Domain.Enums.AuditOutcome.Failed"/>; the Target is the
        ///     User if known, otherwise the provider; the Details name the provider and the reason, never tokens. A
        ///     successful sign-in is a <see cref="SignIn"/> with method <c>fed</c>.
        /// </summary>
        public const string ExternalSignInFailed = "account.external-sign-in-failed";
    }

    /// <summary>
    ///     Accounts at external identity providers linked to Users. The Target is the User; the Details name the
    ///     provider and the identity by its Id, never the tokens of the provider.
    /// </summary>
    public static class ExternalIdentities
    {
        /// <summary>
        ///     An account at a provider was linked to a User, who can sign in through it from now on. The Details name
        ///     how (<c>via account page</c>: the signed-in User linked it; <c>via sign-in prompt</c>: the account had the
        ///     Email of the User, who then signed in with their existing methods to link it). A link created when a
        ///     User signs up through the provider is recorded in <see cref="Users.Provisioned"/>.
        /// </summary>
        public const string Linked = "external-identity.linked";

        /// <summary>
        ///     The link to an account at a provider was removed, by the User (<c>by the User</c>) or by an administrator
        ///     (<c>by an administrator</c>). Existing Sessions stay.
        /// </summary>
        public const string Unlinked = "external-identity.unlinked";
    }

    /// <summary>
    ///     Passkeys (WebAuthn) of a User as a second factor. The Target is the User; the Details name the passkey by its
    ///     Id. A removal by an administrator is <see cref="Users.PasskeyRemoved"/>, a reset <see cref="Users.MfaReset"/>.
    /// </summary>
    public static class Passkeys
    {
        /// <summary>
        ///     A User registered a passkey. From now on they can use it after the password.
        /// </summary>
        public const string Registered = "passkey.registered";

        /// <summary>
        ///     A User renamed a passkey.
        /// </summary>
        public const string Renamed = "passkey.renamed";

        /// <summary>
        ///     A User removed a passkey; all other Sessions and all tokens of the User were revoked.
        /// </summary>
        public const string Removed = "passkey.removed";

        /// <summary>
        ///     A passkey was accepted for the second step of a sign-in or a step-up; the sign-in records its own outcome as
        ///     well.
        /// </summary>
        public const string Used = "passkey.used";

        /// <summary>
        ///     A passkey response was rejected, with the reason in the Details, e.g. an expired challenge, a wrong
        ///     signature, or a signature counter that did not increase (a sign of a cloned authenticator).
        /// </summary>
        public const string Failed = "passkey.failed";
    }

    /// <summary>
    ///     Multi-factor authentication of a User with an authenticator app and recovery codes. The Target is the User.
    ///     A reset by an administrator is <see cref="Users.MfaReset"/>.
    /// </summary>
    public static class Mfa
    {
        /// <summary>
        ///     A User set up an authenticator app and got a first set of recovery codes. From now on they enter a code
        ///     after the password.
        /// </summary>
        public const string Enrolled = "mfa.enrolled";

        /// <summary>
        ///     A User removed their authenticator app and recovery codes (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>;
        ///     all other Sessions and all tokens of the User were revoked), or the removal failed
        ///     (<see cref="Domain.Enums.AuditOutcome.Failed"/>, with the reason in the Details).
        /// </summary>
        public const string Removed = "mfa.removed";

        /// <summary>
        ///     A code of the authenticator app was accepted (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>), or a code
        ///     or recovery code was rejected (<see cref="Domain.Enums.AuditOutcome.Failed"/>, with the reason in the
        ///     Details, e.g. a code that was already used). Recorded for the second step of a sign-in, a step-up and the
        ///     removal; the sign-in records its own outcome as well.
        /// </summary>
        public const string Verified = "mfa.verified";

        /// <summary>
        ///     A User used a recovery code instead of the authenticator app. The Details say how many are left.
        /// </summary>
        public const string RecoveryCodeUsed = "mfa.recovery-code-used";

        /// <summary>
        ///     A User generated a new set of recovery codes; the previous codes no longer work.
        /// </summary>
        public const string RecoveryCodesRegenerated = "mfa.recovery-codes-regenerated";
    }

    /// <summary>
    ///     Consents of Users for third-party Clients. The Target is the User; the Details name the Client of the
    ///     Consent. A granted Consent has that Client as the Client of the event; a revoked one has the Client the
    ///     revocation came through (none for the account page, e.g. the admin interface for an administrator).
    /// </summary>
    public static class Consents
    {
        /// <summary>
        ///     A User approved Scopes for a Client on the consent screen that their Consent did not contain yet: either
        ///     the first approval, or a request for further Scopes. The Details list the added Scopes.
        /// </summary>
        public const string Granted = "consent.granted";

        /// <summary>
        ///     The Consent of a User for a Client was revoked, by the User on the account page or by an administrator,
        ///     and the Grants of the User for the Client were revoked with it.
        /// </summary>
        public const string Revoked = "consent.revoked";
    }

    /// <summary>
    ///     Events of the OAuth endpoints that indicate an attack.
    /// </summary>
    public static class OAuth
    {
        /// <summary>
        ///     A consumed Authorization Code was used again. The Grants issued from it were revoked.
        /// </summary>
        public const string AuthorizationCodeReused = "oauth.authorization-code-reused";

        /// <summary>
        ///     A consumed Refresh Token was used again. Its Grant was revoked.
        /// </summary>
        public const string RefreshTokenReused = "oauth.refresh-token-reused";

        /// <summary>
        ///     A DPoP proof (RFC 9449) that was already accepted was sent again, at the token endpoint or with an Access
        ///     Token. The request was rejected. The Details name the thumbprint of the proof's key, never the proof.
        /// </summary>
        public const string DpopProofReplayed = "oauth.dpop-proof-replayed";
    }

    /// <summary>
    ///     Changes to Users.
    /// </summary>
    public static class Users
    {
        /// <summary>A User was created.</summary>
        public const string Created = "user.created";

        /// <summary>
        ///     A User was created on their first sign-in through an external identity provider that allows sign-up
        ///     (just-in-time provisioning), without a password and with the account at the provider linked. The
        ///     Details name the provider, the identity and the default Groups the User joined.
        /// </summary>
        public const string Provisioned = "user.provisioned";

        /// <summary>
        ///     A person created their own account through self-registration, after confirming their Email with the link
        ///     sent to it. The actor is the new User. The Details say whether the account waits for approval by an
        ///     administrator and whether a password was set.
        /// </summary>
        public const string Registered = "user.registered";

        /// <summary>
        ///     An administrator approved a self-registered User who waited for it; the User can sign in now.
        /// </summary>
        public const string Approved = "user.approved";

        /// <summary>The Email or Name of a User was changed.</summary>
        public const string Updated = "user.updated";

        /// <summary>A User was deleted.</summary>
        public const string Deleted = "user.deleted";

        /// <summary>A User was deactivated.</summary>
        public const string Deactivated = "user.deactivated";

        /// <summary>A User was activated.</summary>
        public const string Activated = "user.activated";

        /// <summary>The lockout of a User was ended.</summary>
        public const string Unlocked = "user.unlocked";

        /// <summary>All Sessions and tokens of a User were revoked.</summary>
        public const string SessionsRevoked = "user.sessions-revoked";

        /// <summary>The password of a User was set by an administrator.</summary>
        public const string PasswordSet = "user.password-set";

        /// <summary>
        ///     An administrator sent a User a password reset link (<see cref="Domain.Enums.AuditOutcome.Succeeded"/>
        ///     once the mail server accepted it), or the email could not be sent (<see cref="Domain.Enums.AuditOutcome.Failed"/>).
        /// </summary>
        public const string PasswordResetSent = "user.password-reset-sent";

        /// <summary>
        ///     An invitation was sent to a new User (<see cref="Domain.Enums.AuditOutcome.Succeeded"/> once the mail
        ///     server accepted it), or it could not be sent (<see cref="Domain.Enums.AuditOutcome.Failed"/>).
        /// </summary>
        public const string InvitationSent = "user.invitation-sent";

        /// <summary>
        ///     A verification link was sent to the Email of a User. Sent by an administrator: Succeeded once the mail
        ///     server accepted it, Failed if it could not be sent. Sent by itself after the User was created or their Email
        ///     was changed: Succeeded once it was queued (the Details say so), Failed if the queue was full; delivery
        ///     failures are then only logged.
        /// </summary>
        public const string EmailVerificationSent = "user.email-verification-sent";

        /// <summary>An administrator marked the Email of a User as verified.</summary>
        public const string EmailMarkedVerified = "user.email-marked-verified";

        /// <summary>
        ///     An administrator reset the multi-factor authentication of a User: the authenticator app, the recovery
        ///     codes and the passkeys were removed, and all Sessions and tokens of the User were revoked.
        /// </summary>
        public const string MfaReset = "user.mfa-reset";

        /// <summary>
        ///     An administrator removed a passkey of a User; all Sessions and tokens of the User were revoked. The Details
        ///     name the passkey.
        /// </summary>
        public const string PasskeyRemoved = "user.passkey-removed";

        /// <summary>A Role was assigned to a User.</summary>
        public const string RoleAssigned = "user.role-assigned";

        /// <summary>A Role was removed from a User.</summary>
        public const string RoleRemoved = "user.role-removed";

        /// <summary>An API Role was assigned to a User. The Details name the API Role and its API.</summary>
        public const string ApiRoleAssigned = "user.api-role-assigned";

        /// <summary>An API Role was removed from a User. The Details name the API Role and its API.</summary>
        public const string ApiRoleRemoved = "user.api-role-removed";
    }

    /// <summary>
    ///     Changes to Roles.
    /// </summary>
    public static class Roles
    {
        /// <summary>A Role was created.</summary>
        public const string Created = "role.created";

        /// <summary>A Role was changed.</summary>
        public const string Updated = "role.updated";

        /// <summary>A Role was deleted.</summary>
        public const string Deleted = "role.deleted";

        /// <summary>A Permission was granted to a Role.</summary>
        public const string PermissionGranted = "role.permission-granted";

        /// <summary>A Permission was revoked from a Role.</summary>
        public const string PermissionRevoked = "role.permission-revoked";
    }

    /// <summary>
    ///     Changes to Groups.
    /// </summary>
    public static class Groups
    {
        /// <summary>A Group was created.</summary>
        public const string Created = "group.created";

        /// <summary>A Group was changed. The Details include whether it is released to applications.</summary>
        public const string Updated = "group.updated";

        /// <summary>A Group was deleted.</summary>
        public const string Deleted = "group.deleted";

        /// <summary>A User was added to a Group.</summary>
        public const string MemberAdded = "group.member-added";

        /// <summary>A User was removed from a Group.</summary>
        public const string MemberRemoved = "group.member-removed";

        /// <summary>A Role was assigned to a Group.</summary>
        public const string RoleAssigned = "group.role-assigned";

        /// <summary>A Role was removed from a Group.</summary>
        public const string RoleRemoved = "group.role-removed";

        /// <summary>An API Role was assigned to a Group. The Details name the API Role and its API.</summary>
        public const string ApiRoleAssigned = "group.api-role-assigned";

        /// <summary>An API Role was removed from a Group. The Details name the API Role and its API.</summary>
        public const string ApiRoleRemoved = "group.api-role-removed";
    }

    /// <summary>
    ///     Changes to API Roles, the Roles an API defines for its own authorization. The Target is the API Role; the
    ///     Details name it and its API.
    /// </summary>
    public static class ApiRoles
    {
        /// <summary>An API Role was created.</summary>
        public const string Created = "api-role.created";

        /// <summary>The Display Name or Description of an API Role was changed.</summary>
        public const string Updated = "api-role.updated";

        /// <summary>An API Role was deleted, and with it its assignments to Users and Groups.</summary>
        public const string Deleted = "api-role.deleted";
    }

    /// <summary>
    ///     Changes to Scopes.
    /// </summary>
    public static class Scopes
    {
        /// <summary>A Scope was created.</summary>
        public const string Created = "scope.created";

        /// <summary>A Scope was changed.</summary>
        public const string Updated = "scope.updated";

        /// <summary>A Scope was deleted.</summary>
        public const string Deleted = "scope.deleted";
    }

    /// <summary>
    ///     Changes to Clients.
    /// </summary>
    public static class Clients
    {
        /// <summary>A Client was registered.</summary>
        public const string Registered = "client.registered";

        /// <summary>A Client was changed.</summary>
        public const string Updated = "client.updated";

        /// <summary>A Client was deleted.</summary>
        public const string Deleted = "client.deleted";

        /// <summary>A Client was enabled.</summary>
        public const string Enabled = "client.enabled";

        /// <summary>A Client was disabled and its Grants were revoked.</summary>
        public const string Disabled = "client.disabled";

        /// <summary>A Redirect URI was added to a Client.</summary>
        public const string RedirectUriAdded = "client.redirect-uri-added";

        /// <summary>A Redirect URI was removed from a Client.</summary>
        public const string RedirectUriRemoved = "client.redirect-uri-removed";

        /// <summary>A Post-logout Redirect URI was added to a Client.</summary>
        public const string PostLogoutRedirectUriAdded = "client.post-logout-redirect-uri-added";

        /// <summary>A Post-logout Redirect URI was removed from a Client.</summary>
        public const string PostLogoutRedirectUriRemoved = "client.post-logout-redirect-uri-removed";

        /// <summary>A Client was allowed to request a Scope.</summary>
        public const string ScopeAllowed = "client.scope-allowed";

        /// <summary>A Client was no longer allowed to request a Scope.</summary>
        public const string ScopeDisallowed = "client.scope-disallowed";

        /// <summary>A Client started to serve a Scope as a resource server.</summary>
        public const string ScopeServed = "client.scope-served";

        /// <summary>A Client stopped serving a Scope.</summary>
        public const string ScopeNoLongerServed = "client.scope-no-longer-served";

        /// <summary>A Client Secret was created.</summary>
        public const string SecretCreated = "client.secret-created";

        /// <summary>A Client Secret was revoked.</summary>
        public const string SecretRevoked = "client.secret-revoked";

        /// <summary>A Client was marked as first-party, so Users are no longer asked for consent.</summary>
        public const string MarkedFirstParty = "client.marked-first-party";

        /// <summary>A Client was marked as third-party again, so Users are asked for consent.</summary>
        public const string MarkedThirdParty = "client.marked-third-party";

        /// <summary>A Confidential Client may now send authorization requests without PKCE.</summary>
        public const string PkceMadeOptional = "client.pkce-made-optional";

        /// <summary>A Client must send PKCE again.</summary>
        public const string PkceRequired = "client.pkce-required";

        /// <summary>Users of a Client must now sign in with multi-factor authentication.</summary>
        public const string MfaRequired = "client.mfa-required";

        /// <summary>Users of a Client no longer need multi-factor authentication.</summary>
        public const string MfaNoLongerRequired = "client.mfa-no-longer-required";

        /// <summary>
        ///     A Client obtained an Access Token for itself with <c>grant_type=client_credentials</c>. The Details list
        ///     the Grant, the Scopes and the expiry, never the token.
        /// </summary>
        public const string TokenIssued = "client.token-issued";

        /// <summary>
        ///     Authora gave up sending a Logout Token to the Back-Channel Logout URI of a Client after the last attempt,
        ///     or without sending once it was older than <c>Authora:BackchannelLogout:MaxAge</c> or the URI does not use
        ///     HTTPS while HTTP is not allowed. Recorded with <see cref="Domain.Enums.AuditOutcome.Failed"/>.
        ///     The Details name the User, the number of attempts and the last error, never the token. The Client may
        ///     still consider the User signed in.
        /// </summary>
        public const string BackchannelLogoutFailed = "client.backchannel-logout-failed";
    }

    /// <summary>
    ///     Changes to external identity providers. The Details never contain the Client Secret.
    /// </summary>
    public static class IdentityProviders
    {
        /// <summary>An identity provider was created.</summary>
        public const string Created = "identity-provider.created";

        /// <summary>An identity provider was changed, including setting or removing its Client Secret.</summary>
        public const string Updated = "identity-provider.updated";

        /// <summary>An identity provider was deleted.</summary>
        public const string Deleted = "identity-provider.deleted";

        /// <summary>An identity provider was enabled; Users can sign in through it.</summary>
        public const string Enabled = "identity-provider.enabled";

        /// <summary>An identity provider was disabled; its linked identities are kept but cannot be used.</summary>
        public const string Disabled = "identity-provider.disabled";
    }

    /// <summary>
    ///     Changes to the appearance of the sign-in and account pages. The Target is the only Branding, by its fixed
    ///     Id.
    /// </summary>
    public static class Branding
    {
        /// <summary>The product name, the colors, the corners, the color scheme, the layout or the footer links were changed.</summary>
        public const string Updated = "branding.updated";

        /// <summary>A logo was uploaded; the Details name its type and size.</summary>
        public const string LogoChanged = "branding.logo-changed";

        /// <summary>The logo was removed.</summary>
        public const string LogoRemoved = "branding.logo-removed";

        /// <summary>A background image was uploaded; the Details name its type and size.</summary>
        public const string BackgroundChanged = "branding.background-changed";

        /// <summary>The background image was removed.</summary>
        public const string BackgroundRemoved = "branding.background-removed";
    }

    /// <summary>
    ///     Changes to how Users sign in. The Target is the only policy, by its fixed Id.
    /// </summary>
    public static class SignInPolicy
    {
        /// <summary>The policy was changed; the Details list every setting.</summary>
        public const string Updated = "sign-in-policy.updated";
    }

    /// <summary>
    ///     Changes to whether people can create their own account. The Target is the only policy, by its fixed Id.
    ///     Registrations themselves are not audited until the account is created (<see cref="Users.Registered"/>):
    ///     anyone can submit them without signing in.
    /// </summary>
    public static class Registration
    {
        /// <summary>The registration policy was changed; the Details list every setting.</summary>
        public const string PolicyUpdated = "registration-policy.updated";
    }

    /// <summary>
    ///     Changes to the texts of the emails. The Target is the email by its type, e.g. <c>password-reset</c>. Test
    ///     emails are not audited.
    /// </summary>
    public static class EmailTemplates
    {
        /// <summary>The texts of an email were changed; the Details list them, <c>built-in</c> for those not changed.</summary>
        public const string Updated = "email-template.updated";

        /// <summary>The texts of an email were reset to the built-in ones.</summary>
        public const string Reset = "email-template.reset";
    }

    /// <summary>
    ///     The lifecycle of the signing keys Authora manages itself (<c>Authora:Oidc:KeyManagement</c> set to
    ///     <c>Automatic</c>). The Target is the key by its <c>kid</c>; the Details name the reason: <c>Scheduled</c>,
    ///     <c>Manual</c> (an administrator started a rotation), <c>Revoked</c> or <c>Recovery</c> (the active key could not
    ///     be decrypted). Scheduled changes have no actor.
    /// </summary>
    public static class SigningKeys
    {
        /// <summary>A key was generated and published; the Details name when it starts to sign.</summary>
        public const string Created = "signing-key.created";

        /// <summary>A key started to sign ID Tokens, Logout Tokens and JWT Access Tokens.</summary>
        public const string Activated = "signing-key.activated";

        /// <summary>A key stopped signing because a newer one took over; it stays published for a while.</summary>
        public const string Retired = "signing-key.retired";

        /// <summary>A retired key was removed from the JWKS after its retention, and its private key deleted.</summary>
        public const string Removed = "signing-key.removed";

        /// <summary>An administrator revoked a key: it was removed from the JWKS at once.</summary>
        public const string Revoked = "signing-key.revoked";
    }

    /// <summary>
    ///     Webhooks that receive audit events. The Target is the webhook; the Details never contain its URL or secret.
    ///     Deliveries themselves are not audited (they would be audited again); see the metric and the logs.
    /// </summary>
    public static class Webhooks
    {
        /// <summary>
        ///     A webhook was created. Its secret was shown once, in the response.
        /// </summary>
        public const string Created = "webhook.created";

        /// <summary>
        ///     A webhook was changed: its Name, URL or filters.
        /// </summary>
        public const string Updated = "webhook.updated";

        /// <summary>
        ///     A webhook was enabled again.
        /// </summary>
        public const string Enabled = "webhook.enabled";

        /// <summary>
        ///     A webhook was disabled. The Details name the reason: <c>Manual</c>, <c>Gone</c> (the receiver answered
        ///     410 Gone) or <c>TooManyFailures</c> (too many consecutive deliveries were given up).
        /// </summary>
        public const string Disabled = "webhook.disabled";

        /// <summary>
        ///     The secret of a webhook was rotated. The previous secret stays valid for 24 hours.
        /// </summary>
        public const string SecretRotated = "webhook.secret-rotated";

        /// <summary>
        ///     A webhook was deleted, with its pending deliveries.
        /// </summary>
        public const string Deleted = "webhook.deleted";
    }

    /// <summary>
    ///     The audit log itself: exports of it.
    /// </summary>
    public static class Audit
    {
        /// <summary>
        ///     An export of the audit log was requested and written, or was cut off (<see cref="Domain.Enums.AuditOutcome.Failed"/>).
        ///     The Details name the range, the Type filter and the number of events written, never their content.
        /// </summary>
        public const string Exported = "audit.exported";
    }

    /// <summary>
    ///     Events of Authora itself.
    /// </summary>
    public static class System
    {
        /// <summary>The first administrator was created from the configuration.</summary>
        public const string AdministratorBootstrapped = "system.administrator-bootstrapped";

        /// <summary>
        ///     The command <c>recover-admin</c> was run on the server: the second factors of an administrator were
        ///     removed, and a link to set a new password was issued. The Target is the User.
        /// </summary>
        public const string AdministratorRecovered = "system.administrator-recovered";

        /// <summary>A Client was created from the configuration, for the admin API or the admin interface.</summary>
        public const string ClientBootstrapped = "system.client-bootstrapped";

        /// <summary>
        ///     The signing key or the published keys changed. The Target is the new signing key, the Details
        ///     list all published keys. Only recorded for key files; automatic keys record <see cref="SigningKeys"/>.
        /// </summary>
        public const string SigningKeysChanged = "system.signing-keys-changed";

        /// <summary>
        ///     The cleanup deletes the start of the audit chain after the retention. The Target is the
        ///     Sequence the chain starts at afterwards; a chain that starts later without such an event is reported as
        ///     broken by the verification.
        /// </summary>
        public const string AuditChainTruncated = "system.audit-chain-truncated";
    }
}
