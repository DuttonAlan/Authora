// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.IdentityProviders;

/// <summary>
///     Applies the sign-up settings of a create or update request to an identity provider.
/// </summary>
internal static class SignUpSettings
{
    /// <summary>
    ///     Applies whether people can sign up and the allowed domains; null leaves a setting unchanged.
    /// </summary>
    /// <param name="provider">The tracked provider.</param>
    /// <param name="allowSignUp">Whether people can sign up, or null.</param>
    /// <param name="allowedEmailDomains">The allowed domains, or null.</param>
    /// <exception cref="DomainValidationException">Thrown when a setting is invalid.</exception>
    public static void Configure(IdentityProvider provider, bool? allowSignUp, IReadOnlyList<string>? allowedEmailDomains)
    {
        if (allowSignUp is not null || allowedEmailDomains is not null)
        {
            provider.ConfigureSignUp(allowSignUp ?? provider.AllowSignUp, allowedEmailDomains ?? provider.AllowedEmailDomains);
        }
    }

    /// <summary>
    ///     Sets the default Groups; null leaves them unchanged.
    /// </summary>
    /// <remarks>
    ///     Every User who signs up through the provider joins them, so a Group that is not yet a default Group is checked
    ///     with <see cref="PrivilegeGuard.EnsureCanSetDefaultGroupAsync"/>, like adding a member. The caller must hold
    ///     the transaction of <see cref="PrivilegeGuard.BeginChangeAsync"/> until the provider is saved.
    /// </remarks>
    /// <param name="provider">The tracked provider, with its default Groups.</param>
    /// <param name="defaultGroupIds">The Ids of the default Groups, or null.</param>
    /// <param name="eventType">The audit event type of the change, recorded as failed if a Group is denied.</param>
    /// <param name="groupRepository">An Instance of a IGroupRepository to load the Groups.</param>
    /// <param name="privilegeGuard">Checks that the caller may give the Groups' rights to Users who sign up.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the Groups are set.</returns>
    /// <exception cref="DomainValidationException">Thrown when there are too many Groups or a Group does not exist.</exception>
    /// <exception cref="Exceptions.ForbiddenException">Thrown when the caller may not make a Group a default Group.</exception>
    public static async Task SetDefaultGroupsAsync(
        IdentityProvider provider,
        IReadOnlyList<Guid>? defaultGroupIds,
        string eventType,
        IGroupRepository groupRepository,
        PrivilegeGuard privilegeGuard,
        CancellationToken cancellationToken)
    {
        if (defaultGroupIds is null)
        {
            return;
        }

        var ids = defaultGroupIds.Distinct().ToList();

        if (ids.Count > IdentityProvider.MaxDefaultGroups)
        {
            throw new DomainValidationException($"At most {IdentityProvider.MaxDefaultGroups} default Groups can be set.", nameof(defaultGroupIds));
        }

        var groups = new List<Group>(ids.Count);

        foreach (var id in ids)
        {
            var group = await groupRepository.GetGroupById(id, cancellationToken)
                ?? throw new DomainValidationException($"Group '{id}' does not exist.", nameof(defaultGroupIds));

            // A Group that already is a default Group was checked when it was added, like an existing member.
            if (provider.DefaultGroups.All(existing => existing.Id != group.Id))
            {
                await privilegeGuard.EnsureCanSetDefaultGroupAsync(
                    group,
                    AuditEntry.ForIdentityProvider(eventType, provider.Id, $"Slug '{provider.Slug}', default Group '{group.Name}' ({group.Id})"),
                    cancellationToken);
            }

            groups.Add(group);
        }

        provider.SetDefaultGroups(groups);
    }

    /// <summary>
    ///     Describes the settings for the audit log.
    /// </summary>
    /// <param name="provider">The provider.</param>
    /// <returns>A description, e.g. <c>sign-up on, allowed domains [example.com], default Groups [employees]</c>.</returns>
    public static string Describe(IdentityProvider provider)
    {
        var domains = string.Join(", ", provider.AllowedEmailDomains);
        var groups = string.Join(", ", provider.DefaultGroups.Select(group => group.Name).Order(StringComparer.Ordinal));

        return $"sign-up {(provider.AllowSignUp ? "on" : "off")}, allowed domains [{domains}], default Groups [{groups}]";
    }
}
