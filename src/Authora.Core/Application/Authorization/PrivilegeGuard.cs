// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Authorization;

/// <summary>
///     Enforces that nobody grants more than they hold: a caller who is not an administrator can only give out
///     Permissions they hold themselves, and can only act on Users whose Permissions are a subset of their own.
///     Only an administrator can assign the administrator Role or act on an administrator, and only an administrator
///     can give themselves API Roles, directly or through a Group.
/// </summary>
/// <remarks>
///     The caller is the User of the current request (<see cref="IAuditActorAccessor"/>). Without one, or if that
///     User cannot sign in, every check is denied, even against a User or Role without Permissions. Call <see cref="BeginChangeAsync"/> before loading what is checked and commit the transaction after
///     saving the change: every checked change holds the same lock, so e.g. the target cannot gain the administrator
///     Role between the check and setting its password. A denied attempt is recorded in the audit log with
///     <see cref="AuditOutcome.Failed"/> and throws a <see cref="ForbiddenException"/>.
/// </remarks>
/// <param name="userRepository">An Instance of a IUserRepository to load the caller and the target User.</param>
/// <param name="roleRepository">An Instance of a IRoleRepository to load the Roles of a Group.</param>
/// <param name="groupRepository">An Instance of a IGroupRepository to check whether the caller is a member of a Group.</param>
/// <param name="actorAccessor">Provides the caller of the current request.</param>
/// <param name="auditLog">The audit log to record denied attempts.</param>
/// <param name="logger">The Logger to record denied attempts.</param>
public sealed class PrivilegeGuard(
    IUserRepository userRepository,
    IRoleRepository roleRepository,
    IGroupRepository groupRepository,
    IAuditActorAccessor actorAccessor,
    IAuditLog auditLog,
    ILogger<PrivilegeGuard> logger)
{
    // Permissions that only an administrator can give out, with the reason: holding them is not enough to hand them on.
    private static readonly Dictionary<string, string> AdministratorOnlyPermissions = new(StringComparer.Ordinal)
    {
        [PermissionNames.Clients.ManageFirstParty] = "a first-party Client gets the codes of any signed-in User without consent",
        [PermissionNames.Webhooks.Manage] = "a webhook sends audit events to any URL",
        [PermissionNames.SignInPolicy.Update] = "the sign-in policy decides how every User signs in",
        [PermissionNames.Registration.Update] = "turning on registration lets anyone create an account"
    };

    /// <summary>
    ///     Starts the transaction that holds the privilege lock, see <see cref="IUserRepository.BeginPrivilegeChangeAsync"/>.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The transaction, which holds the lock.</returns>
    public Task<ITransaction> BeginChangeAsync(CancellationToken cancellationToken = default)
        => userRepository.BeginPrivilegeChangeAsync(cancellationToken);

    /// <summary>
    ///     Ensures that the caller may assign a Role to a User or a Group: the caller is an administrator, or the Role
    ///     is not the administrator Role and the caller holds all of its Permissions.
    /// </summary>
    /// <param name="role">The Role, with its Permissions loaded.</param>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the caller may not assign the Role.</exception>
    public async Task EnsureCanAssignRoleAsync(Role role, AuditEntry attempt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(role);

        await EnsureCanGrantRolesAsync([role], attempt, cancellationToken);
    }

    /// <summary>
    ///     Ensures that the caller may add a User to a Group: the caller is an administrator or holds all
    ///     Permissions of all Roles of the Group.
    /// </summary>
    /// <param name="group">The Group, with its Roles loaded.</param>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the caller may not add Users to the Group.</exception>
    public async Task EnsureCanGrantRolesOfGroupAsync(Group group, AuditEntry attempt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(group);

        if (group.Roles.Count == 0)
        {
            return;
        }

        var roles = await roleRepository.GetRolesWithPermissionsByIds(
            group.Roles.Select(role => role.Id).ToList(),
            cancellationToken);

        await EnsureCanGrantRolesAsync(roles, attempt, cancellationToken);
    }

    /// <summary>
    ///     Ensures that the caller may assign an API Role to a User: the caller is an administrator, or the User is
    ///     someone else. API Roles hold no Permissions of Authora, so there is nothing to compare, but nobody except an
    ///     administrator may give themselves rights in an application.
    /// </summary>
    /// <param name="userId">Id of the User who gets the API Role.</param>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the caller would give themselves the API Role.</exception>
    public async Task EnsureCanAssignApiRoleToUserAsync(Guid userId, AuditEntry attempt, CancellationToken cancellationToken = default)
    {
        var caller = await GetCallerAsync(attempt, cancellationToken);

        if (!caller.IsAdministrator && caller.Id == userId)
        {
            throw await DenyAsync(caller.Id, attempt, "Only an administrator can assign API Roles to themselves.", cancellationToken);
        }
    }

    /// <summary>
    ///     Ensures that the caller may assign an API Role to a Group: the caller is an administrator, or neither a
    ///     member of the Group nor able to become one by signing up, so nobody except an administrator gives themselves
    ///     rights in an application through a Group. A default Group of an identity provider counts as the caller's own,
    ///     because the caller could sign up through the provider, see <see cref="EnsureCanSetDefaultGroupAsync"/>.
    /// </summary>
    /// <param name="groupId">Id of the Group.</param>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the caller is a member of the Group or it is a default Group.</exception>
    public async Task EnsureCanAssignApiRoleToGroupAsync(Guid groupId, AuditEntry attempt, CancellationToken cancellationToken = default)
    {
        var caller = await GetCallerAsync(attempt, cancellationToken);

        if (caller.IsAdministrator)
        {
            return;
        }

        if (await groupRepository.IsMember(groupId, caller.Id, cancellationToken))
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                "Only an administrator can assign API Roles to a Group they are a member of.",
                cancellationToken);
        }

        if (await groupRepository.IsDefaultGroupOfIdentityProvider(groupId, cancellationToken))
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                "Only an administrator can assign API Roles to a default Group of an identity provider: the caller could sign up through the provider.",
                cancellationToken);
        }
    }

    /// <summary>
    ///     Ensures that the caller may add a User to a Group with API Roles, which gives the User those API Roles: the
    ///     caller is an administrator, or holds <see cref="PermissionNames.Groups.AssignApiRoles"/> and adds someone
    ///     else. Does nothing if the Group has no API Roles.
    /// </summary>
    /// <param name="group">The Group, with its API Roles loaded.</param>
    /// <param name="userId">Id of the User who joins the Group.</param>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the caller may not give the User the API Roles of the Group.</exception>
    public async Task EnsureCanGrantApiRolesOfGroupAsync(
        Group group,
        Guid userId,
        AuditEntry attempt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(group);

        if (group.ApiRoles.Count == 0)
        {
            return;
        }

        var caller = await GetCallerAsync(attempt, cancellationToken);

        if (caller.IsAdministrator)
        {
            return;
        }

        if (!caller.Permissions.Contains(PermissionNames.Groups.AssignApiRoles))
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                $"The Group has API Roles, so adding members needs the Permission '{PermissionNames.Groups.AssignApiRoles}'.",
                cancellationToken);
        }

        if (caller.Id == userId)
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                "Only an administrator can add themselves to a Group with API Roles.",
                cancellationToken);
        }
    }

    /// <summary>
    ///     Ensures that the caller is an administrator, for a change whose effect cannot be compared with the caller's
    ///     Permissions, e.g. a new Issuer for an identity provider through which accounts are linked.
    /// </summary>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="reason">Why only an administrator may make the change, for the response and the audit log.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the caller is no administrator.</exception>
    public async Task EnsureIsAdministratorAsync(AuditEntry attempt, string reason, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(reason);

        var caller = await GetCallerAsync(attempt, cancellationToken);

        if (!caller.IsAdministrator)
        {
            throw await DenyAsync(caller.Id, attempt, reason, cancellationToken);
        }
    }

    /// <summary>
    ///     Ensures that the caller may make a Group a default Group of an identity provider, which adds every User who
    ///     signs up through the provider to it: the caller may grant all Roles of the Group, as for adding a member,
    ///     and, if the Group has API Roles, the caller is an administrator. The future members are unknown and may be
    ///     the caller, who can sign up through the provider, and only an administrator gives themselves API Roles.
    /// </summary>
    /// <param name="group">The Group, with its Roles and API Roles loaded.</param>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the caller may not make the Group a default Group.</exception>
    public async Task EnsureCanSetDefaultGroupAsync(Group group, AuditEntry attempt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(group);

        await EnsureCanGrantRolesOfGroupAsync(group, attempt, cancellationToken);

        if (group.ApiRoles.Count == 0)
        {
            return;
        }

        var caller = await GetCallerAsync(attempt, cancellationToken);

        if (!caller.IsAdministrator)
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                "Only an administrator can make a Group with API Roles a default Group: the caller could sign up through the provider.",
                cancellationToken);
        }
    }

    /// <summary>
    ///     Ensures that the caller may grant a Permission to a Role: the caller is an administrator or holds the
    ///     Permission, unless it is one that only an administrator can give out.
    /// </summary>
    /// <param name="permission">The Permission.</param>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the caller does not hold the Permission.</exception>
    public async Task EnsureCanGrantPermissionAsync(
        Permission permission,
        AuditEntry attempt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(permission);

        var caller = await GetCallerAsync(attempt, cancellationToken);

        if (!caller.IsAdministrator && AdministratorOnlyPermissions.TryGetValue(permission.Name, out var reason))
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                $"Only an administrator can grant the Permission '{permission.Name}': {reason}.",
                cancellationToken);
        }

        if (!caller.IsAdministrator && !caller.Permissions.Contains(permission.Name))
        {
            throw await DenyAsync(caller.Id, attempt, $"The caller does not hold the Permission '{permission.Name}'.", cancellationToken);
        }
    }

    /// <summary>
    ///     Ensures that the caller may act on a User, e.g. set its password or deactivate it: the caller is an
    ///     administrator, or the User is no administrator and all its effective Permissions are held by the caller.
    ///     Does nothing if the User does not exist.
    /// </summary>
    /// <param name="userId">Id of the target User.</param>
    /// <param name="attempt">The audit event of the change, recorded as failed if it is denied.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the check passed.</returns>
    /// <exception cref="ForbiddenException">Thrown when the User has rights that the caller does not hold.</exception>
    public async Task EnsureCanActOnUserAsync(Guid userId, AuditEntry attempt, CancellationToken cancellationToken = default)
    {
        var caller = await GetCallerAsync(attempt, cancellationToken);

        if (caller.IsAdministrator)
        {
            return;
        }

        var target = await userRepository.GetUserWithPermissionsById(userId, cancellationToken);

        if (target is null)
        {
            return;
        }

        var targetRoles = target.GetEffectiveRoles().ToList();

        if (targetRoles.Any(role => role.IsAdministrator))
        {
            throw await DenyAsync(caller.Id, attempt, "Only an administrator can act on an administrator.", cancellationToken);
        }

        var missing = MissingPermissions(caller, targetRoles);

        if (missing.Count > 0)
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                $"The User has Permissions that the caller does not hold: {FormatNames(missing)}.",
                cancellationToken);
        }
    }

    private async Task EnsureCanGrantRolesAsync(
        IReadOnlyCollection<Role> roles,
        AuditEntry attempt,
        CancellationToken cancellationToken)
    {
        var caller = await GetCallerAsync(attempt, cancellationToken);

        if (caller.IsAdministrator)
        {
            return;
        }

        if (roles.Any(role => role.IsAdministrator))
        {
            throw await DenyAsync(caller.Id, attempt, "Only an administrator can assign the administrator Role.", cancellationToken);
        }

        // Same rule as EnsureCanGrantPermissionAsync: the Role hands the Permission out.
        var administratorOnly = roles
            .SelectMany(role => role.Permissions)
            .FirstOrDefault(permission => AdministratorOnlyPermissions.ContainsKey(permission.Name));

        if (administratorOnly is not null)
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                $"Only an administrator can assign a Role with the Permission '{administratorOnly.Name}': {AdministratorOnlyPermissions[administratorOnly.Name]}.",
                cancellationToken);
        }

        var missing = MissingPermissions(caller, roles);

        if (missing.Count > 0)
        {
            throw await DenyAsync(
                caller.Id,
                attempt,
                $"The caller does not hold all Permissions of the Role: {FormatNames(missing)}.",
                cancellationToken);
        }
    }

    private async Task<Caller> GetCallerAsync(AuditEntry attempt, CancellationToken cancellationToken)
    {
        // Rejected explicitly: an empty set of Permissions would still pass the checks against a User or Role without
        // Permissions, e.g. setting the password of a User without Roles outside of a request.
        if (actorAccessor.Current.UserId is not { } callerId)
        {
            throw await DenyAsync(null, attempt, "The request has no signed-in User.", cancellationToken);
        }

        var user = await userRepository.GetUserWithPermissionsById(callerId, cancellationToken);

        // Same rule as the PermissionEvaluator: a User who cannot sign in holds no rights.
        if (user is null || !user.CanSignIn)
        {
            throw await DenyAsync(callerId, attempt, "The caller does not exist or cannot sign in.", cancellationToken);
        }

        var roles = user.GetEffectiveRoles().ToList();

        return new Caller(
            callerId,
            roles.Any(role => role.IsAdministrator),
            roles.SelectMany(role => role.Permissions).Select(permission => permission.Name).ToHashSet(StringComparer.Ordinal));
    }

    private static List<string> MissingPermissions(Caller caller, IEnumerable<Role> roles)
    {
        return roles
            .SelectMany(role => role.Permissions)
            .Select(permission => permission.Name)
            .Where(name => !caller.Permissions.Contains(name))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static string FormatNames(IEnumerable<string> names)
        => string.Join(", ", names.Select(name => $"'{name}'"));

    /// <summary>
    ///     Records a denied attempt in the audit log and the log.
    /// </summary>
    /// <returns>The exception for the caller to throw.</returns>
    private async Task<ForbiddenException> DenyAsync(
        Guid? callerId,
        AuditEntry attempt,
        string reason,
        CancellationToken cancellationToken)
    {
        await auditLog.RecordNowAsync(
            attempt with
            {
                Outcome = AuditOutcome.Failed,
                Details = attempt.Details is null ? $"Denied: {reason}" : $"{attempt.Details}. Denied: {reason}"
            },
            cancellationToken);

        // The type of the attempted change is in the audit event, so the log only names the target.
        logger.PrivilegeDenied(callerId, attempt.TargetType, attempt.TargetId, reason);

        return new ForbiddenException(reason);
    }

    /// <summary>
    ///     The rights of the caller.
    /// </summary>
    /// <param name="Id">Id of the caller.</param>
    /// <param name="IsAdministrator">Whether the caller has the administrator Role.</param>
    /// <param name="Permissions">The Names of the effective Permissions of the caller.</param>
    private sealed record Caller(Guid Id, bool IsAdministrator, IReadOnlySet<string> Permissions);
}
