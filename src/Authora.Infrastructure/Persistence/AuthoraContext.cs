// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Authora.Infrastructure.Persistence;

/// <summary>
///     The DbContext to interact with the Database.
/// </summary>
public sealed class AuthoraContext(DbContextOptions<AuthoraContext> options) : DbContext(options)
{
    /// <summary>
    ///     The Users Table.
    /// </summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>
    ///     The Clients Table. Client Secrets and Redirect URIs are loaded and saved together with their Client.
    /// </summary>
    public DbSet<Client> Clients => Set<Client>();

    /// <summary>
    ///     The Roles Table.
    /// </summary>
    public DbSet<Role> Roles => Set<Role>();

    /// <summary>
    ///     The Groups Table.
    /// </summary>
    public DbSet<Group> Groups => Set<Group>();

    /// <summary>
    ///     The API Roles Table.
    /// </summary>
    public DbSet<ApiRole> ApiRoles => Set<ApiRole>();

    /// <summary>
    ///     The Permissions Table.
    /// </summary>
    public DbSet<Permission> Permissions => Set<Permission>();

    /// <summary>
    ///     The Scopes Table.
    /// </summary>
    public DbSet<Scope> Scopes => Set<Scope>();

    /// <summary>
    ///     The appearance of the sign-in and account pages, at most one row.
    /// </summary>
    public DbSet<Branding> Branding => Set<Branding>();

    /// <summary>
    ///     The logos of Clients.
    /// </summary>
    public DbSet<ClientLogo> ClientLogos => Set<ClientLogo>();

    /// <summary>
    ///     The authenticator apps of Users, with their encrypted secrets.
    /// </summary>
    public DbSet<TotpAuthenticator> TotpAuthenticators => Set<TotpAuthenticator>();

    /// <summary>
    ///     The hashes of the recovery codes of Users.
    /// </summary>
    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();

    /// <summary>
    ///     The passkeys of Users, with their public keys.
    /// </summary>
    public DbSet<Passkey> Passkeys => Set<Passkey>();

    /// <summary>
    ///     The hashes of the challenges of WebAuthn ceremonies in the <c>auth</c> schema.
    /// </summary>
    public DbSet<PasskeyChallenge> PasskeyChallenges => Set<PasskeyChallenge>();

    /// <summary>
    ///     The external OpenID Connect identity providers, with their encrypted Client Secrets.
    /// </summary>
    public DbSet<IdentityProvider> IdentityProviders => Set<IdentityProvider>();

    /// <summary>
    ///     The accounts at external identity providers linked to Users.
    /// </summary>
    public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();

    /// <summary>
    ///     The Sessions Table in the <c>auth</c> schema.
    /// </summary>
    public DbSet<Session> Sessions => Set<Session>();

    /// <summary>
    ///     The pending sign-ins that wait for a second factor, in the <c>auth</c> schema.
    /// </summary>
    public DbSet<SignInChallenge> SignInChallenges => Set<SignInChallenge>();

    /// <summary>
    ///     The codes sent by email to sign in, in the <c>auth</c> schema.
    /// </summary>
    public DbSet<EmailSignInCode> EmailSignInCodes => Set<EmailSignInCode>();

    /// <summary>
    ///     How Users sign in, a table with at most one row.
    /// </summary>
    public DbSet<SignInPolicy> SignInPolicies => Set<SignInPolicy>();

    /// <summary>
    ///     Whether people can create their own account, a table with at most one row.
    /// </summary>
    public DbSet<RegistrationPolicy> RegistrationPolicies => Set<RegistrationPolicy>();

    /// <summary>
    ///     The texts administrators chose for the emails, per email type and language.
    /// </summary>
    public DbSet<EmailTemplate> EmailTemplates => Set<EmailTemplate>();

    /// <summary>
    ///     The self-registrations that wait for the link to be opened, in the <c>auth</c> schema.
    /// </summary>
    public DbSet<PendingRegistration> PendingRegistrations => Set<PendingRegistration>();

    /// <summary>
    ///     The registration emails sent in the last hour, counted per address, in the <c>auth</c> schema.
    /// </summary>
    public DbSet<RegistrationEmail> RegistrationEmails => Set<RegistrationEmail>();

    /// <summary>
    ///     The browsers in which Users signed in before.
    /// </summary>
    public DbSet<KnownDevice> KnownDevices => Set<KnownDevice>();

    /// <summary>
    ///     The Authorization Codes Table in the <c>auth</c> schema.
    /// </summary>
    public DbSet<AuthorizationCode> AuthorizationCodes => Set<AuthorizationCode>();

    /// <summary>
    ///     The pushed authorization requests (RFC 9126) Table in the <c>auth</c> schema.
    /// </summary>
    public DbSet<PushedAuthorizationRequest> PushedAuthorizationRequests => Set<PushedAuthorizationRequest>();

    /// <summary>
    ///     The Grants Table in the <c>auth</c> schema.
    /// </summary>
    public DbSet<Grant> Grants => Set<Grant>();

    /// <summary>
    ///     The Access Tokens Table in the <c>auth</c> schema.
    /// </summary>
    public DbSet<AccessToken> AccessTokens => Set<AccessToken>();

    /// <summary>
    ///     The Refresh Tokens Table in the <c>auth</c> schema.
    /// </summary>
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    /// <summary>
    ///     The accepted DPoP proofs (RFC 9449) in the <c>auth</c> schema, which reject replays.
    /// </summary>
    public DbSet<UsedDpopProof> UsedDpopProofs => Set<UsedDpopProof>();

    /// <summary>
    ///     The Consents of Users for Clients in the <c>auth</c> schema. Their Scopes are loaded and saved with them.
    /// </summary>
    public DbSet<Consent> Consents => Set<Consent>();

    /// <summary>
    ///     The outbox of back-channel logout notifications in the <c>auth</c> schema.
    /// </summary>
    public DbSet<BackchannelLogoutNotification> BackchannelLogoutNotifications => Set<BackchannelLogoutNotification>();

    /// <summary>
    ///     The signing keys Authora manages itself, with their encrypted private keys, in the <c>auth</c> schema.
    /// </summary>
    public DbSet<ManagedSigningKey> SigningKeys => Set<ManagedSigningKey>();

    /// <summary>
    ///     The one-time tokens of email links in the <c>auth</c> schema.
    /// </summary>
    public DbSet<EmailToken> EmailTokens => Set<EmailToken>();

    /// <summary>
    ///     The Audit Events Table in the <c>audit</c> schema.
    /// </summary>
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    /// <summary>
    ///     The hash chain of the audit events in the <c>audit</c> schema.
    /// </summary>
    public DbSet<AuditChainLink> AuditChainLinks => Set<AuditChainLink>();

    /// <summary>
    ///     The webhooks that receive audit events, in the <c>audit</c> schema.
    /// </summary>
    public DbSet<Webhook> Webhooks => Set<Webhook>();

    /// <summary>
    ///     The deliveries of audit events to webhooks, in the <c>audit</c> schema.
    /// </summary>
    public DbSet<WebhookDelivery> WebhookDeliveries => Set<WebhookDelivery>();

    /// <summary>
    ///     The audit events that still have to be matched against the webhooks, in the <c>audit</c> schema.
    /// </summary>
    public DbSet<WebhookOutboxEntry> WebhookOutboxEntries => Set<WebhookOutboxEntry>();

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(AuthoraContext).Assembly);
    }
}
