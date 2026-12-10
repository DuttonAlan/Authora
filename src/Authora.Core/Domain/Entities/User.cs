// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net.Mail;

using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Represents a User, the identity that signs in to Authora.
/// </summary>
/// <remarks>
///     A User can only be created via <see cref="Create(string, string, string, string)"/> or, for a User who signs
///     up through an external identity provider, <see cref="CreateWithoutPassword(string, string, string)"/>, so a
///     User without a valid Email can never exist. A User without a password signs in through a linked account
///     until they set one.
/// </remarks>
public sealed class User
{
    /// <summary>
    ///     Maximum length of an Email (RFC 5321).
    /// </summary>
    public const int EmailMaxLength = 254;

    /// <summary>
    ///     Maximum length of the First Name and of the Last Name.
    /// </summary>
    public const int NameMaxLength = 50;

    /// <summary>
    ///     Domain of the placeholder Email of a deleted User. <c>.invalid</c> is reserved (RFC 2606), and
    ///     <see cref="SetEmail(string)"/> rejects this domain, so no other User can take a placeholder.
    /// </summary>
    public const string DeletedEmailDomain = "deleted.invalid";

    /// <summary>
    ///     Maximum length of the <see cref="Locale"/>, a BCP 47 language tag.
    /// </summary>
    public const int LocaleMaxLength = 35;

    private readonly List<Role> _roles = [];

    private readonly List<Group> _groups = [];

    private readonly List<ApiRole> _apiRoles = [];

    private User()
    {
    }

    /// <summary>
    ///     Id of the User. Also used as the <c>sub</c> claim in issued tokens.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Email of the User as entered. Used for display and sending emails.
    ///     Set via <see cref="SetEmail(string)"/>.
    /// </summary>
    public string Email { get; private set; } = null!;

    /// <summary>
    ///     Normalized Email of the User (trimmed and lowercase). Used for uniqueness checks and lookups.
    ///     Set via <see cref="SetEmail(string)"/>.
    /// </summary>
    public string NormalizedEmail { get; private set; } = null!;

    /// <summary>
    ///     Point in time (UTC) when the User proved to receive email at <see cref="Email"/>, or an administrator marked
    ///     it as verified, or <see langword="null"/> if the address is not verified. Reset when the address changes.
    ///     Set via <see cref="MarkEmailVerified(DateTime)"/>.
    /// </summary>
    public DateTime? EmailVerifiedAt { get; private set; }

    /// <summary>
    ///     Whether <see cref="Email"/> is verified, released as the <c>email_verified</c> claim.
    /// </summary>
    public bool IsEmailVerified => EmailVerifiedAt is not null;

    /// <summary>
    ///     First Name of the User. Set via <see cref="SetFirstName(string)"/>.
    /// </summary>
    public string FirstName { get; private set; } = null!;

    /// <summary>
    ///     Last Name of the User. Set via <see cref="SetLastName(string)"/>.
    /// </summary>
    public string LastName { get; private set; } = null!;

    /// <summary>
    ///     The language the User chose for the pages and emails, as a BCP 47 tag such as <c>de</c>, or
    ///     <see langword="null"/> if they chose none. Released as the <c>locale</c> claim. Set via
    ///     <see cref="SetLocale(string?)"/>.
    /// </summary>
    public string? Locale { get; private set; }

    /// <summary>
    ///     Hash of the password of the User, or <see langword="null"/> if the User has none (signed up through an
    ///     external identity provider, or deleted). The plain-text password is never stored.
    ///     Set via <see cref="SetPasswordHash(string)"/>.
    /// </summary>
    public string? PasswordHash { get; private set; }

    /// <summary>
    ///     Whether the User has a password and can sign in with it.
    /// </summary>
    public bool HasPassword => PasswordHash is not null;

    /// <summary>
    ///     Number of failed login attempts in a row. Reset after a successful login or via <see cref="Unlock"/>.
    /// </summary>
    public int FailedLoginCount { get; private set; }

    /// <summary>
    ///     Point in time (UTC) until which the User is locked out after too many failed login attempts,
    ///     or <see langword="null"/> if the User is not locked out. Reset via <see cref="Unlock"/>.
    /// </summary>
    public DateTime? LockoutEndAt { get; private set; }

    /// <summary>
    ///     State of the User. Only <see cref="UserState.Active"/> and <see cref="UserState.Inactive"/> Users can sign in.
    ///     Changed via <see cref="Activate"/>, <see cref="Deactivate"/> and <see cref="MarkDeleted"/>.
    /// </summary>
    public UserState State { get; private set; } = UserState.Active;

    /// <summary>
    ///     Point in time (UTC) when the User was created.
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    ///     Point in time (UTC) when the User was last modified, or <see langword="null"/> if it was never modified.
    /// </summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>
    ///     Point in time (UTC) of the last successful login, or <see langword="null"/> if the User never logged in.
    /// </summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    ///     Whether the User created their own account through self-registration. Set via
    ///     <see cref="Register(string, string, string, string?)"/>.
    /// </summary>
    public bool IsSelfRegistered { get; private set; }

    /// <summary>
    ///     Random value that changes on security-relevant events. Sessions and Refresh Tokens that were
    ///     issued with a different value are no longer valid.
    /// </summary>
    public Guid SecurityStamp { get; private set; } = Guid.NewGuid();

    /// <summary>
    ///     Roles assigned directly to the User. The User has all Permissions of these Roles.
    /// </summary>
    public IReadOnlyCollection<Role> Roles => _roles;

    /// <summary>
    ///     Groups the User is a member of. The User also has all Roles of these Groups.
    /// </summary>
    public IReadOnlyCollection<Group> Groups => _groups;

    /// <summary>
    ///     API Roles assigned directly to the User. The User also has the API Roles of their Groups.
    /// </summary>
    public IReadOnlyCollection<ApiRole> ApiRoles => _apiRoles;

    /// <summary>
    ///     Whether the User may sign in and use tokens: the User is <see cref="UserState.Active"/> or
    ///     <see cref="UserState.Inactive"/>. Does not check the lockout, see <see cref="IsLockedOut(DateTime)"/>.
    /// </summary>
    public bool CanSignIn => State is UserState.Active or UserState.Inactive;

    /// <summary>
    ///     Whether the User was invited and has not chosen a password yet: they have none and never signed in. Users who
    ///     signed up through an external identity provider have no password either, but signed in when they were created.
    /// </summary>
    /// <remarks>
    ///     A self-registered User is never invited: they chose how to sign in themselves, also when they have no password
    ///     and have not signed in yet because they waited for approval.
    /// </remarks>
    public bool IsInvitationPending => PasswordHash is null && LastLoginAt is null && !IsSelfRegistered && State != UserState.Deleted;

    /// <summary>
    ///     Whether the User registered themselves and waits for an administrator to approve the account.
    /// </summary>
    public bool IsPendingApproval => State == UserState.PendingApproval;

    /// <summary>
    ///     Creates a new <see cref="UserState.Active"/> User.
    /// </summary>
    /// <param name="email">The Email of the User.</param>
    /// <param name="firstName">The First Name of the User.</param>
    /// <param name="lastName">The Last Name of the User.</param>
    /// <param name="passwordHash">The hash of the initial password. The plain-text password must never be passed to the domain.</param>
    /// <returns>The created User.</returns>
    /// <exception cref="ArgumentException">Thrown when a value is empty or too long, or the Email is not valid.</exception>
    public static User Create(string email, string firstName, string lastName, string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        var user = new User();

        user.SetFirstName(firstName);
        user.SetLastName(lastName);
        user.SetEmail(email);
        user.PasswordHash = passwordHash;

        return user;
    }

    /// <summary>
    ///     Creates a new <see cref="UserState.Active"/> User without a password: one who signs up through an external
    ///     identity provider and uses the linked account until they set a password, or one who is invited by email.
    /// </summary>
    /// <param name="email">The Email of the User.</param>
    /// <param name="firstName">The First Name of the User.</param>
    /// <param name="lastName">The Last Name of the User.</param>
    /// <returns>The created User.</returns>
    /// <exception cref="DomainValidationException">Thrown when a value is empty or too long, or the Email is not valid.</exception>
    public static User CreateWithoutPassword(string email, string firstName, string lastName)
    {
        var user = new User();

        user.SetFirstName(firstName);
        user.SetLastName(lastName);
        user.SetEmail(email);

        return user;
    }

    /// <summary>
    ///     Creates a new <see cref="UserState.Active"/> User who registered themselves (<see cref="IsSelfRegistered"/>),
    ///     with a password or, while the sign-in policy offers none, without one.
    /// </summary>
    /// <param name="email">The Email of the User.</param>
    /// <param name="firstName">The First Name of the User.</param>
    /// <param name="lastName">The Last Name of the User.</param>
    /// <param name="passwordHash">The hash of the chosen password, or <see langword="null"/> for none. The plain-text password must never be passed to the domain.</param>
    /// <returns>The created User.</returns>
    /// <exception cref="DomainValidationException">Thrown when a value is empty or too long, or the Email is not valid.</exception>
    public static User Register(string email, string firstName, string lastName, string? passwordHash)
    {
        var user = passwordHash is null
            ? CreateWithoutPassword(email, firstName, lastName)
            : Create(email, firstName, lastName, passwordHash);

        user.IsSelfRegistered = true;

        return user;
    }

    /// <summary>
    ///     Sets the First Name of the User. Leading and trailing whitespace is removed.
    /// </summary>
    /// <param name="firstName">The new First Name of the User.</param>
    /// <exception cref="ArgumentException">Thrown when the First Name is empty, only whitespace or too long.</exception>
    public void SetFirstName(string firstName)
    {
        FirstName = ValidateName(firstName, nameof(firstName));
    }

    /// <summary>
    ///     Sets the Last Name of the User. Leading and trailing whitespace is removed.
    /// </summary>
    /// <param name="lastName">The new Last Name of the User.</param>
    /// <exception cref="ArgumentException">Thrown when the Last Name is empty, only whitespace or too long.</exception>
    public void SetLastName(string lastName)
    {
        LastName = ValidateName(lastName, nameof(lastName));
    }

    /// <summary>
    ///     Sets the language of the User. Whether Authora offers it is checked by the application.
    /// </summary>
    /// <param name="locale">A BCP 47 language tag such as <c>de</c>, or null or empty for none.</param>
    /// <exception cref="DomainValidationException">Thrown when the value is too long or no language tag.</exception>
    public void SetLocale(string? locale)
    {
        Locale = NormalizeLocale(locale);
    }

    /// <summary>
    ///     Checks a language tag as it is stored for a User or a registration: trimmed, and null if empty.
    /// </summary>
    /// <param name="locale">A BCP 47 language tag such as <c>de</c>, or null.</param>
    /// <returns>The trimmed tag, or null.</returns>
    /// <exception cref="DomainValidationException">Thrown when the value is too long or no language tag.</exception>
    public static string? NormalizeLocale(string? locale)
    {
        var trimmed = locale?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > LocaleMaxLength)
        {
            throw new DomainValidationException($"Locale must not be longer than {LocaleMaxLength} characters.", nameof(locale));
        }

        // Letters, digits and hyphens, starting with a letter, e.g. de or de-AT; no empty subtags.
        if (!char.IsAsciiLetter(trimmed[0])
            || trimmed.EndsWith('-')
            || trimmed.Contains("--", StringComparison.Ordinal)
            || !trimmed.All(character => char.IsAsciiLetterOrDigit(character) || character == '-'))
        {
            throw new DomainValidationException("Locale must be a language tag such as 'de' or 'de-AT'.", nameof(locale));
        }

        return trimmed;
    }

    /// <summary>
    ///     Sets a new password hash and rotates the <see cref="SecurityStamp"/>,
    ///     which invalidates all existing Sessions and Refresh Tokens.
    /// </summary>
    /// <param name="passwordHash">The hash of the new password. The plain-text password must never be passed to the domain.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="passwordHash"/> is empty.</exception>
    public void SetPasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        PasswordHash = passwordHash;
        RotateSecurityStamp();
    }

    /// <summary>
    ///     Replaces the password hash with a new hash of the same password, e.g. after the hashing parameters were
    ///     increased. Unlike <see cref="SetPasswordHash(string)"/>, it does not rotate the <see cref="SecurityStamp"/>,
    ///     because the password did not change.
    /// </summary>
    /// <param name="passwordHash">The new hash of the current password.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="passwordHash"/> is empty.</exception>
    public void RehashPassword(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        PasswordHash = passwordHash;
    }

    /// <summary>
    ///     Checks whether the User is locked out after too many failed sign-in attempts.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns><see langword="true"/> if the lockout has not ended yet.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="now"/> is not in UTC.</exception>
    public bool IsLockedOut(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        return LockoutEndAt > now;
    }

    /// <summary>
    ///     Records a successful sign-in: resets the failed attempts, sets <see cref="LastLoginAt"/> and makes an
    ///     <see cref="UserState.Inactive"/> User <see cref="UserState.Active"/> again.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="now"/> is not in UTC.</exception>
    public void RecordSuccessfulSignIn(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        FailedLoginCount = 0;
        LockoutEndAt = null;
        LastLoginAt = now;

        if (State == UserState.Inactive)
        {
            State = UserState.Active;
        }
    }

    /// <summary>
    ///     Assigns a Role to the User. Does nothing if the Role is already assigned.
    /// </summary>
    /// <remarks>
    ///     <see cref="Roles"/> must be loaded, otherwise the duplicate check cannot work.
    /// </remarks>
    /// <param name="role">The Role to assign.</param>
    public void AssignRole(Role role)
    {
        ArgumentNullException.ThrowIfNull(role);

        if (!_roles.Any(x => x.Id == role.Id))
        {
            _roles.Add(role);
        }
    }

    /// <summary>
    ///     Removes a Role from the User. Does nothing if the Role is not assigned.
    /// </summary>
    /// <param name="roleId">The Id of the Role to remove.</param>
    public void RemoveRole(Guid roleId)
    {
        _roles.RemoveAll(x => x.Id == roleId);
    }

    /// <summary>
    ///     Adds the User to a Group. Does nothing if the User is already a member.
    /// </summary>
    /// <remarks>
    ///     <see cref="Groups"/> must be loaded, otherwise the duplicate check cannot work.
    /// </remarks>
    /// <param name="group">The Group to join.</param>
    public void JoinGroup(Group group)
    {
        ArgumentNullException.ThrowIfNull(group);

        if (!_groups.Any(x => x.Id == group.Id))
        {
            _groups.Add(group);
        }
    }

    /// <summary>
    ///     Removes the User from a Group. Does nothing if the User is not a member.
    /// </summary>
    /// <param name="groupId">The Id of the Group to leave.</param>
    public void LeaveGroup(Guid groupId)
    {
        _groups.RemoveAll(x => x.Id == groupId);
    }

    /// <summary>
    ///     Gets all Roles of the User: the directly assigned Roles and the Roles of their Groups, each Role once.
    /// </summary>
    /// <remarks>
    ///     <see cref="Roles"/>, <see cref="Groups"/> and the Roles of the Groups must be loaded.
    /// </remarks>
    /// <returns>The effective Roles of the User.</returns>
    public IEnumerable<Role> GetEffectiveRoles()
    {
        return _roles
            .Concat(_groups.SelectMany(group => group.Roles))
            .DistinctBy(role => role.Id);
    }

    /// <summary>
    ///     Assigns an API Role to the User. Does nothing if it is already assigned.
    /// </summary>
    /// <remarks>
    ///     <see cref="ApiRoles"/> must be loaded, otherwise the duplicate check cannot work.
    /// </remarks>
    /// <param name="apiRole">The API Role to assign.</param>
    public void AssignApiRole(ApiRole apiRole)
    {
        ArgumentNullException.ThrowIfNull(apiRole);

        if (!_apiRoles.Any(x => x.Id == apiRole.Id))
        {
            _apiRoles.Add(apiRole);
        }
    }

    /// <summary>
    ///     Removes an API Role from the User. Does nothing if it is not assigned.
    /// </summary>
    /// <param name="apiRoleId">The Id of the API Role to remove.</param>
    public void RemoveApiRole(Guid apiRoleId)
    {
        _apiRoles.RemoveAll(x => x.Id == apiRoleId);
    }

    /// <summary>
    ///     Gets all API Roles of the User: the directly assigned ones and those of their Groups, each once.
    /// </summary>
    /// <remarks>
    ///     <see cref="ApiRoles"/>, <see cref="Groups"/> and the API Roles of the Groups must be loaded.
    /// </remarks>
    /// <returns>The effective API Roles of the User.</returns>
    public IEnumerable<ApiRole> GetEffectiveApiRoles()
    {
        return _apiRoles
            .Concat(_groups.SelectMany(group => group.ApiRoles))
            .DistinctBy(apiRole => apiRole.Id);
    }

    /// <summary>
    ///     Generates a new <see cref="SecurityStamp"/>, which invalidates all existing Sessions and Refresh Tokens.
    ///     Call it e.g. on password change, deactivation or "sign out everywhere".
    /// </summary>
    public void RotateSecurityStamp()
    {
        SecurityStamp = Guid.NewGuid();
    }

    /// <summary>
    ///     Makes the User <see cref="UserState.Active"/>, so the User can sign in again.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the User is deleted, which is final, or waits for approval, see <see cref="Approve"/>.</exception>
    public void Activate()
    {
        EnsureNotDeleted();

        // Services check this first and return 409, so an approval is always recorded as one.
        if (State == UserState.PendingApproval)
        {
            throw new InvalidOperationException("A User who waits for approval is approved, not activated.");
        }

        State = UserState.Active;
    }

    /// <summary>
    ///     Makes a newly self-registered User <see cref="UserState.PendingApproval"/>, so they cannot sign in until an
    ///     administrator approves the account with <see cref="Approve"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the User did not register themselves, signed in already or is not active.</exception>
    public void RequireApproval()
    {
        if (!IsSelfRegistered || State != UserState.Active || LastLoginAt is not null)
        {
            throw new InvalidOperationException("Only a new User can wait for approval.");
        }

        State = UserState.PendingApproval;
    }

    /// <summary>
    ///     Approves a self-registered User who waits for it: makes them <see cref="UserState.Active"/>, so they can sign in.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the User does not wait for approval. Services check this first.</exception>
    public void Approve()
    {
        if (State != UserState.PendingApproval)
        {
            throw new InvalidOperationException("The User does not wait for approval.");
        }

        State = UserState.Active;
    }

    /// <summary>
    ///     Makes the User <see cref="UserState.Deactivated"/>, so the User can no longer sign in,
    ///     and rotates the <see cref="SecurityStamp"/>, which invalidates all existing Sessions and Refresh Tokens.
    /// </summary>
    /// <remarks>
    ///     Does not check whether the User is the last administrator. Callers must check this first.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when the User is deleted, which is final, or waits for approval.</exception>
    public void Deactivate()
    {
        EnsureNotDeleted();

        // Services check this first and return 409. Otherwise deactivating and activating would let the User in
        // without an approval.
        if (State == UserState.PendingApproval)
        {
            throw new InvalidOperationException("A User who waits for approval is approved or deleted, not deactivated.");
        }

        State = UserState.Deactivated;
        RotateSecurityStamp();
    }

    /// <summary>
    ///     Makes the User <see cref="UserState.Deleted"/>, which is final, and rotates the <see cref="SecurityStamp"/>,
    ///     which invalidates all existing Sessions and Refresh Tokens. The record and its Id are kept for history.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Erases the personal data (GDPR Art. 17): the Email becomes a placeholder, which frees the Email for a new
    ///         User, the Name becomes "Deleted User" and the password hash is removed.
    ///     </para>
    ///     <para>
    ///         Does not check whether the User is the last administrator. Callers must check this first.
    ///     </para>
    /// </remarks>
    public void MarkDeleted()
    {
        State = UserState.Deleted;

        Email = $"deleted-{Id:N}@{DeletedEmailDomain}";
        NormalizedEmail = Email;
        EmailVerifiedAt = null;
        FirstName = "Deleted";
        LastName = "User";
        Locale = null;
        PasswordHash = null;

        RotateSecurityStamp();
    }

    /// <summary>
    ///     Resets the failed login attempts and ends a lockout, so the User can sign in again right away.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the User is deleted, which is final.</exception>
    public void Unlock()
    {
        EnsureNotDeleted();

        FailedLoginCount = 0;
        LockoutEndAt = null;
    }

    // Services check this first and return 409. This is the last line of defense if a new code path forgets it.
    private void EnsureNotDeleted()
    {
        if (State == UserState.Deleted)
        {
            throw new InvalidOperationException("A deleted User cannot be changed.");
        }
    }

    /// <summary>
    ///     Marks <see cref="Email"/> as verified, e.g. after the User opened a verification link. Does nothing if it is
    ///     already verified, so the original point in time is kept.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="now"/> is not in UTC.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the User is deleted, which is final.</exception>
    public void MarkEmailVerified(DateTime now)
    {
        UtcGuard.EnsureUtc(now);
        EnsureNotDeleted();

        EmailVerifiedAt ??= now;
    }

    /// <summary>
    ///     Sets the <see cref="Email"/> and the <see cref="NormalizedEmail"/> of the User. A different address is no
    ///     longer verified (<see cref="EmailVerifiedAt"/>); a change of case only keeps the verification.
    /// </summary>
    /// <param name="email">The new Email of the User.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="email"/> is empty, too long, not a valid Email or uses the <see cref="DeletedEmailDomain"/>.</exception>
    public void SetEmail(string email)
    {
        DomainValidationException.ThrowIfNullOrWhiteSpace(email);

        var trimmed = email.Trim();

        if (trimmed.Length > EmailMaxLength)
        {
            throw new DomainValidationException($"Email must not be longer than {EmailMaxLength} characters.", nameof(email));
        }

        // MailAddress also accepts "Name <a@b.c>", so the parsed address must equal the input.
        if (!MailAddress.TryCreate(trimmed, out var address) || address.Address != trimmed)
        {
            throw new DomainValidationException("Email is not valid.", nameof(email));
        }

        // Otherwise a User could take the placeholder of another User, whose deletion would then fail on the unique index.
        if (string.Equals(address.Host, DeletedEmailDomain, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainValidationException($"Emails of the domain {DeletedEmailDomain} are reserved.", nameof(email));
        }

        var normalized = Normalize(trimmed);

        // The proof was for the old mailbox. Lookups ignore case, so only a different normalized address counts.
        if (!string.Equals(normalized, NormalizedEmail, StringComparison.Ordinal))
        {
            EmailVerifiedAt = null;
        }

        Email = trimmed;
        NormalizedEmail = normalized;
    }

    /// <summary>
    ///     Normalizes an Email for uniqueness checks and lookups by trimming it and converting it to lowercase.
    /// </summary>
    /// <param name="email">The Email to normalize.</param>
    /// <returns>The normalized Email.</returns>
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();

    private static string ValidateName(string name, string paramName)
    {
        DomainValidationException.ThrowIfNullOrWhiteSpace(name, paramName);

        var trimmed = name.Trim();

        if (trimmed.Length > NameMaxLength)
        {
            throw new DomainValidationException($"Name must not be longer than {NameMaxLength} characters.", paramName);
        }

        return trimmed;
    }
}
