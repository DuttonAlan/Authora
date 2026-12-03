// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Represents a Role that an API (a <see cref="Client"/> with a <see cref="Client.ResourceIdentifier"/>) defines
///     for its own authorization, e.g. <c>manager</c> for an orders API. Released as <c>roles</c> only in tokens whose
///     audience is that API.
/// </summary>
/// <remarks>
///     <para>
///         API Roles are not <see cref="Role"/>s: they hold no Permissions and never grant access to the admin API.
///         Authora only assigns them to Users (<see cref="User.AssignApiRole(ApiRole)"/>) and Groups
///         (<see cref="Group.AssignApiRole(ApiRole)"/>) and tells the API which of them a User has; the API decides
///         what they mean.
///     </para>
///     <para>
///         An API Role can only be created via <see cref="Create(Guid, string, string, string?)"/>, so an API Role with
///         an invalid Name can never exist. It is deleted together with its API.
///     </para>
/// </remarks>
public sealed class ApiRole
{
    /// <summary>
    ///     Maximum length of the Name.
    /// </summary>
    public const int NameMaxLength = Scope.NameMaxLength;

    /// <summary>
    ///     Maximum length of the Display Name.
    /// </summary>
    public const int DisplayNameMaxLength = 100;

    /// <summary>
    ///     Maximum length of the Description.
    /// </summary>
    public const int DescriptionMaxLength = 500;

    /// <summary>
    ///     Regular expression the Name must match: the same characters as a Scope Name, see <see cref="Scope.NamePattern"/>.
    /// </summary>
    public const string NamePattern = Scope.NamePattern;

    /// <summary>
    ///     Used by EF Core to materialize an API Role from the database.
    /// </summary>
    private ApiRole()
    {
    }

    /// <summary>
    ///     Id of the API Role.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Id of the API (the <see cref="Entities.Client"/>) that defines the API Role.
    /// </summary>
    public Guid ClientId { get; private set; }

    /// <summary>
    ///     The API that defines the API Role. Only set when it was loaded with the API Role.
    /// </summary>
    public Client? Client { get; private set; }

    /// <summary>
    ///     Name of the API Role as released in the <c>roles</c> claim, e.g. <c>manager</c>. Unique per API,
    ///     case-sensitive and without spaces. Cannot be changed after creation, because the API checks it.
    /// </summary>
    public string Name { get; private set; } = null!;

    /// <summary>
    ///     Human-readable Name of the API Role, e.g. shown in the admin interface.
    ///     Set via <see cref="SetDisplayName(string)"/>.
    /// </summary>
    public string DisplayName { get; private set; } = null!;

    /// <summary>
    ///     Optional Description of what the API Role allows. Set via <see cref="SetDescription(string?)"/>.
    /// </summary>
    public string? Description { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when the API Role was created.
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    ///     Point in time (UTC) when the API Role was last modified, or <see langword="null"/> if it was never modified.
    /// </summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>
    ///     Creates a new API Role.
    /// </summary>
    /// <param name="clientId">The Id of the API that defines the API Role. The caller checks that it is an API.</param>
    /// <param name="name">The Name of the API Role, unique per API, see <see cref="NamePattern"/>.</param>
    /// <param name="displayName">The human-readable Name of the API Role.</param>
    /// <param name="description">The optional Description of the API Role.</param>
    /// <returns>The created API Role.</returns>
    /// <exception cref="DomainValidationException">Thrown when a value is empty, too long or the Name has an invalid format.</exception>
    public static ApiRole Create(Guid clientId, string name, string displayName, string? description = null)
    {
        if (clientId == Guid.Empty)
        {
            throw new DomainValidationException("The API is required.", nameof(clientId));
        }

        DomainValidationException.ThrowIfNullOrWhiteSpace(name);

        var trimmed = name.Trim();

        if (!Scope.IsValidName(trimmed))
        {
            throw new DomainValidationException(
                $"Name must be at most {NameMaxLength} characters and only contain printable ASCII characters except space, '\"' and '\\'.",
                nameof(name));
        }

        var apiRole = new ApiRole
        {
            ClientId = clientId,
            Name = trimmed
        };

        apiRole.SetDisplayName(displayName);
        apiRole.SetDescription(description);

        return apiRole;
    }

    /// <summary>
    ///     Sets the human-readable Name of the API Role.
    /// </summary>
    /// <param name="displayName">The new Display Name of the API Role.</param>
    /// <exception cref="DomainValidationException">Thrown when the Display Name is empty or too long.</exception>
    public void SetDisplayName(string displayName)
    {
        DomainValidationException.ThrowIfNullOrWhiteSpace(displayName);

        var trimmed = displayName.Trim();

        if (trimmed.Length > DisplayNameMaxLength)
        {
            throw new DomainValidationException($"Display Name must not be longer than {DisplayNameMaxLength} characters.", nameof(displayName));
        }

        DisplayName = trimmed;
    }

    /// <summary>
    ///     Sets the Description of the API Role. An empty Description removes it.
    /// </summary>
    /// <param name="description">The new Description of the API Role, or null or empty to remove it.</param>
    /// <exception cref="DomainValidationException">Thrown when the Description is too long.</exception>
    public void SetDescription(string? description)
    {
        var trimmed = description?.Trim();

        if (trimmed?.Length > DescriptionMaxLength)
        {
            throw new DomainValidationException($"Description must not be longer than {DescriptionMaxLength} characters.", nameof(description));
        }

        Description = string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
