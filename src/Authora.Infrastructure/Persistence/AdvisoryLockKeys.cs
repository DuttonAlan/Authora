// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Infrastructure.Persistence;

/// <summary>
///     Keys of the PostgreSQL advisory locks (<c>pg_advisory_xact_lock</c>, and <c>pg_try_advisory_lock</c> for
///     <see cref="Cleanup"/>). Each key must be unique, otherwise unrelated operations block each other. They also
///     coordinate several instances of Authora against one database: work that must run once takes a lock instead of
///     relying on a leader instance.
/// </summary>
internal static class AdvisoryLockKeys
{
    /// <summary>
    ///     Serializes seeding across instances.
    /// </summary>
    public const long Seed = 0x4155_5448_4F52_41; // "AUTHORA"

    /// <summary>
    ///     Serializes changes that can remove administrator access and changes that are checked against the
    ///     Permissions of the caller (<c>PrivilegeGuard</c>), so these checks stay valid until the change is committed.
    /// </summary>
    public const long Privileges = 0x5052_4956_494C_4547; // "PRIVILEG"

    /// <summary>
    ///     Serializes the sealing of audit events, so the Sequence of the chain has no gaps or forks.
    /// </summary>
    public const long AuditChain = 0x4155_4443_4841_494E; // "AUDCHAIN"

    /// <summary>
    ///     Held for a whole run of the cleanup of expired data (<c>pg_try_advisory_lock</c>, session-level), so only
    ///     one instance cleans at a time. An instance that finds it held skips its run.
    /// </summary>
    public const long Cleanup = 0x434C_4541_4E55_50; // "CLEANUP"

    /// <summary>
    ///     Serializes recording a change of the key files, so instances that load the same keys record the change
    ///     only once, and every change of the keys Authora manages itself (maintenance, rotation, revocation), so only
    ///     one instance changes the key set at a time.
    /// </summary>
    public const long SigningKeys = 0x5349_474E_4B45_5953; // "SIGNKEYS"

    /// <summary>
    ///     First key of the two-key locks (<c>pg_advisory_xact_lock(int, int)</c>, a key space of its own) that
    ///     serialize replacing the email tokens of one User and purpose. The second key is derived from both.
    /// </summary>
    public const int EmailTokens = 0x454D_4C54; // "EMLT"

    /// <summary>
    ///     First key of the two-key locks that serialize issuing codes to sign in by email to one User, so the number
    ///     per hour is counted and the new code saved in one step. The second key is derived from the User's Id.
    /// </summary>
    public const int EmailSignInCodes = 0x454D_4C43; // "EMLC"

    /// <summary>
    ///     First key of the two-key locks that serialize changes to the Consent of one User for one Client. The second
    ///     key is derived from both Ids.
    /// </summary>
    public const int Consents = 0x434F_4E53; // "CONS"

    /// <summary>
    ///     First key of the two-key locks that serialize changes to the multi-factor authentication of one User: setup,
    ///     confirmation, new recovery codes, removal, reset and deletion, and linking an account at an identity provider, which deletion removes. The second key is derived from the User's Id.
    /// </summary>
    public const int Mfa = 0x4D46_4155; // "MFAU"

    /// <summary>
    ///     First key of the two-key locks that serialize changes to the settings of one Client that are checked against
    ///     each other: the API settings (Resource Identifier and whether the resource parameter is required), and
    ///     whether DPoP is required against the Redirect URI of the admin interface. The second key is derived from the
    ///     Client's Id.
    /// </summary>
    public const int ClientSettings = 0x4150_4953; // "APIS"

    /// <summary>
    ///     First key of the two-key locks that serialize linking accounts through one identity provider with changing
    ///     its Issuer, so a link is never saved for subjects of another Issuer. The second key is derived from the
    ///     provider's Id.
    /// </summary>
    public const int IdentityProviderLinks = 0x4944_504C; // "IDPL"

    /// <summary>
    ///     First key of the two-key locks that serialize the self-registrations of one Email: counting the emails of the
    ///     last hour against storing a new request, and confirming one request against confirming another, so one
    ///     User at most is created. The second key is derived from the normalized Email.
    /// </summary>
    public const int Registrations = 0x5245_4749; // "REGI"
}
