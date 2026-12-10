// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Authorization;

/// <summary>
///     The Names of all Permissions that Authora checks.
/// </summary>
/// <remarks>
///     This is the single list used by the seeder and the authorization policies. A Permission only has an effect
///     when an endpoint checks it, so Permissions are defined here instead of through the API.
/// </remarks>
public static class PermissionNames
{
    /// <summary>
    ///     Permissions to manage Users.
    /// </summary>
    public static class Users
    {
        /// <summary>
        ///     Read Users, their Roles, their Groups, their effective Permissions and their Consents.
        /// </summary>
        public const string Read = "users.read";

        /// <summary>
        ///     Create Users.
        /// </summary>
        public const string Create = "users.create";

        /// <summary>
        ///     Change the Email and Name of Users, send them email verification links, and mark their Email as verified.
        /// </summary>
        public const string Update = "users.update";

        /// <summary>
        ///     Delete Users.
        /// </summary>
        public const string Delete = "users.delete";

        /// <summary>
        ///     Activate, deactivate and unlock Users, and revoke their Sessions and Consents.
        /// </summary>
        public const string ManageAccess = "users.manage-access";

        /// <summary>
        ///     Set the password of Users, or send them a password reset link.
        /// </summary>
        public const string SetPassword = "users.set-password";

        /// <summary>
        ///     Reset the multi-factor authentication of Users: remove their authenticator app and recovery codes, e.g.
        ///     after they lost their phone. Signs them out everywhere.
        /// </summary>
        public const string ResetMfa = "users.reset-mfa";

        /// <summary>
        ///     Assign Roles to Users and remove them. Whoever has this Permission can give themselves any Role.
        /// </summary>
        public const string AssignRoles = "users.assign-roles";

        /// <summary>
        ///     Assign the API Roles of any API to Users and remove them. Grants rights in the applications, not in
        ///     Authora, so it is separate from <see cref="AssignRoles"/>. Only an administrator can assign API Roles to
        ///     themselves.
        /// </summary>
        public const string AssignApiRoles = "users.assign-api-roles";
    }

    /// <summary>
    ///     Permissions to manage Roles.
    /// </summary>
    public static class Roles
    {
        /// <summary>
        ///     Read Roles and their Permissions.
        /// </summary>
        public const string Read = "roles.read";

        /// <summary>
        ///     Create Roles.
        /// </summary>
        public const string Create = "roles.create";

        /// <summary>
        ///     Change Roles.
        /// </summary>
        public const string Update = "roles.update";

        /// <summary>
        ///     Delete Roles.
        /// </summary>
        public const string Delete = "roles.delete";

        /// <summary>
        ///     Grant Permissions to Roles and revoke them. Whoever has this Permission can give their own Roles any
        ///     Permission.
        /// </summary>
        public const string GrantPermissions = "roles.grant-permissions";
    }

    /// <summary>
    ///     Permissions to manage Groups.
    /// </summary>
    public static class Groups
    {
        /// <summary>
        ///     Read Groups, their Roles and their members.
        /// </summary>
        public const string Read = "groups.read";

        /// <summary>
        ///     Create Groups.
        /// </summary>
        public const string Create = "groups.create";

        /// <summary>
        ///     Change Groups.
        /// </summary>
        public const string Update = "groups.update";

        /// <summary>
        ///     Delete Groups.
        /// </summary>
        public const string Delete = "groups.delete";

        /// <summary>
        ///     Add Users to Groups and remove them. Whoever has this Permission can give themselves the Roles of any
        ///     Group.
        /// </summary>
        public const string ManageMembers = "groups.manage-members";

        /// <summary>
        ///     Assign Roles to Groups and remove them. Whoever has this Permission can give their own Groups any Role
        ///     except the administrator Role.
        /// </summary>
        public const string AssignRoles = "groups.assign-roles";

        /// <summary>
        ///     Assign the API Roles of any API to Groups and remove them, and add members to Groups that have API Roles.
        ///     Only an administrator can do either for a Group they are a member of, or add themselves.
        /// </summary>
        public const string AssignApiRoles = "groups.assign-api-roles";
    }

    /// <summary>
    ///     Permissions to read Permissions.
    /// </summary>
    public static class Permissions
    {
        /// <summary>
        ///     Read all Permissions.
        /// </summary>
        public const string Read = "permissions.read";
    }

    /// <summary>
    ///     Permissions to manage Scopes.
    /// </summary>
    public static class Scopes
    {
        /// <summary>
        ///     Read Scopes.
        /// </summary>
        public const string Read = "scopes.read";

        /// <summary>
        ///     Create Scopes.
        /// </summary>
        public const string Create = "scopes.create";

        /// <summary>
        ///     Change Scopes.
        /// </summary>
        public const string Update = "scopes.update";

        /// <summary>
        ///     Delete Scopes.
        /// </summary>
        public const string Delete = "scopes.delete";
    }

    /// <summary>
    ///     Permissions to manage Clients.
    /// </summary>
    public static class Clients
    {
        /// <summary>
        ///     Read Clients, including the metadata of their Secrets.
        /// </summary>
        public const string Read = "clients.read";

        /// <summary>
        ///     Register Clients.
        /// </summary>
        public const string Create = "clients.create";

        /// <summary>
        ///     Change Clients, their Redirect URIs, allowed Scopes and served Scopes, and enable or disable them.
        /// </summary>
        public const string Update = "clients.update";

        /// <summary>
        ///     Delete Clients.
        /// </summary>
        public const string Delete = "clients.delete";

        /// <summary>
        ///     Create and revoke Client Secrets.
        /// </summary>
        public const string ManageSecrets = "clients.manage-secrets";

        /// <summary>
        ///     Mark Clients as first-party, so Users are not asked for consent, and as third-party again. Redirect URIs
        ///     and Scopes cannot be added to a first-party Client, so <see cref="Update"/> alone cannot send its codes
        ///     elsewhere, e.g. those of the admin interface. Whoever has this Permission and <see cref="Update"/> can
        ///     let any Client obtain the Scopes it is allowed without asking the User.
        /// </summary>
        public const string ManageFirstParty = "clients.manage-first-party";
    }

    /// <summary>
    ///     Permissions to manage external identity providers.
    /// </summary>
    public static class IdentityProviders
    {
        /// <summary>
        ///     Read identity providers, without their Client Secrets, which are never returned.
        /// </summary>
        public const string Read = "identity-providers.read";

        /// <summary>
        ///     Create, change, enable, disable and delete identity providers and set their Client Secrets. Whoever has
        ///     this Permission decides who can sign up; default Groups are checked by <see cref="PrivilegeGuard"/>, and
        ///     only an administrator changes the Issuer of a provider through which accounts are linked.
        /// </summary>
        public const string Manage = "identity-providers.manage";
    }

    /// <summary>
    ///     Permissions for the appearance of the sign-in and account pages.
    /// </summary>
    public static class Branding
    {
        /// <summary>
        ///     Read the product name, the colors and the logo. They are public on the pages anyway.
        /// </summary>
        public const string Read = "branding.read";

        /// <summary>
        ///     Change the product name, the colors and the logo, which every User sees when signing in.
        /// </summary>
        public const string Update = "branding.update";
    }

    /// <summary>
    ///     Permissions for how Users sign in.
    /// </summary>
    public static class SignInPolicy
    {
        /// <summary>
        ///     Read which ways to sign in are on and when a second step is needed.
        /// </summary>
        public const string Read = "sign-in-policy.read";

        /// <summary>
        ///     Change how all Users sign in. It can weaken every account or lock Users out, so only an administrator can
        ///     grant this Permission.
        /// </summary>
        public const string Update = "sign-in-policy.update";
    }

    /// <summary>
    ///     Permissions for self-registration, whether people can create their own account.
    /// </summary>
    public static class Registration
    {
        /// <summary>
        ///     Read whether self-registration is on and whether new accounts wait for approval.
        /// </summary>
        public const string Read = "registration.read";

        /// <summary>
        ///     Turn self-registration on or off and decide whether new accounts wait for approval. Turning it on lets
        ///     anyone create an account, so only an administrator can grant this Permission.
        /// </summary>
        public const string Update = "registration.update";
    }

    /// <summary>
    ///     Permissions for the texts of the emails Authora sends.
    /// </summary>
    public static class EmailTemplates
    {
        /// <summary>
        ///     Read the texts of the emails, built-in and changed.
        /// </summary>
        public const string Read = "email-templates.read";

        /// <summary>
        ///     Change the texts of the emails, reset them, and send test emails to oneself. Every User reads these emails,
        ///     e.g. the links to reset a password.
        /// </summary>
        public const string Update = "email-templates.update";
    }

    /// <summary>
    ///     Permissions for the keys that sign ID Tokens, Logout Tokens and JWT Access Tokens.
    /// </summary>
    public static class SigningKeys
    {
        /// <summary>
        ///     Read the signing keys and their schedule. Private keys are never returned.
        /// </summary>
        public const string Read = "signing-keys.read";

        /// <summary>
        ///     Start a rotation and revoke keys. Revoking the active key makes every token it signed invalid once
        ///     Clients fetch the JWKS again.
        /// </summary>
        public const string Rotate = "signing-keys.rotate";
    }

    /// <summary>
    ///     Permissions to monitor Authora.
    /// </summary>
    public static class Health
    {
        /// <summary>
        ///     Read the detailed health report at <c>/health/details</c>, including the database schema version.
        /// </summary>
        public const string Read = "health.read";
    }

    /// <summary>
    ///     Permissions to manage the webhooks that receive audit events.
    /// </summary>
    public static class Webhooks
    {
        /// <summary>
        ///     Read the webhooks, their filters, their state and their delivery history. Never their secrets.
        /// </summary>
        public const string Read = "webhooks.read";

        /// <summary>
        ///     Create, change, enable, disable, rotate the secret of, test and delete webhooks. A webhook sends audit events,
        ///     which contain e-mail addresses and IP addresses, to any URL, so only an administrator can grant this Permission.
        /// </summary>
        public const string Manage = "webhooks.manage";
    }

    /// <summary>
    ///     Permissions to read the audit log.
    /// </summary>
    public static class Audit
    {
        /// <summary>
        ///     Search the audit log, including who signed in from which IP address.
        /// </summary>
        public const string Read = "audit.read";

        /// <summary>
        ///     Verify the hash chain of the audit log. Reads every event, so it is a Permission of its own.
        /// </summary>
        public const string Verify = "audit.verify";

        /// <summary>
        ///     Export audit events in bulk, as NDJSON for archiving. Reads every event of a range, so it is a Permission of its own.
        /// </summary>
        public const string Export = "audit.export";
    }

    /// <summary>
    ///     All Permission Names.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Users.Read,
        Users.Create,
        Users.Update,
        Users.Delete,
        Users.ManageAccess,
        Users.SetPassword,
        Users.ResetMfa,
        Users.AssignRoles,
        Users.AssignApiRoles,
        Roles.Read,
        Roles.Create,
        Roles.Update,
        Roles.Delete,
        Roles.GrantPermissions,
        Groups.Read,
        Groups.Create,
        Groups.Update,
        Groups.Delete,
        Groups.ManageMembers,
        Groups.AssignRoles,
        Groups.AssignApiRoles,
        Permissions.Read,
        Scopes.Read,
        Scopes.Create,
        Scopes.Update,
        Scopes.Delete,
        Clients.Read,
        Clients.Create,
        Clients.Update,
        Clients.Delete,
        Clients.ManageSecrets,
        Clients.ManageFirstParty,
        IdentityProviders.Read,
        IdentityProviders.Manage,
        Branding.Read,
        Branding.Update,
        SignInPolicy.Read,
        SignInPolicy.Update,
        Registration.Read,
        Registration.Update,
        EmailTemplates.Read,
        EmailTemplates.Update,
        SigningKeys.Read,
        SigningKeys.Rotate,
        Health.Read,
        Webhooks.Read,
        Webhooks.Manage,
        Audit.Read,
        Audit.Verify,
        Audit.Export
    ];
}
