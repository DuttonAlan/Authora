// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Defines a contract for API Role operations.
/// </summary>
/// <remarks>
///     API Roles are changed by loading them tracked via <see cref="GetApiRoleById"/>, changing them through their
///     methods and calling <see cref="SaveChangesAsync"/>. Assignments belong to the User or the Group, see
///     <see cref="User.AssignApiRole(ApiRole)"/> and <see cref="Group.AssignApiRole(ApiRole)"/>.
/// </remarks>
public interface IApiRoleRepository
{
    /// <summary>
    ///     Creates a new API Role.
    /// </summary>
    /// <param name="apiRole">The API Role to create.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the API Role is saved.</returns>
    /// <exception cref="Application.Exceptions.ConflictException">Thrown when a concurrent request created an API Role with the same Name for the API.</exception>
    public Task CreateApiRole(ApiRole apiRole, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets an API Role by Id, including its API.
    /// </summary>
    /// <param name="id">Id of the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The tracked API Role, or null if it does not exist.</returns>
    public Task<ApiRole?> GetApiRoleById(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the API Roles of an API, ordered by their Name.
    /// </summary>
    /// <param name="clientId">Id of the API.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The API Roles of the API.</returns>
    public Task<IReadOnlyList<ApiRole>> GetApiRolesOfClient(Guid clientId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Checks whether an API already has an API Role with the given Name.
    /// </summary>
    /// <param name="clientId">Id of the API.</param>
    /// <param name="name">The Name of the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>True if the Name is already used by the API.</returns>
    public Task<bool> NameExists(Guid clientId, string name, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the Names of the effective API Roles of a User for one API: the directly assigned ones and those of
    ///     the User's Groups, each once, ordered by Name. Empty for a User who cannot sign in (deactivated or deleted).
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="clientId">Id of the API.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The Names of the API Roles.</returns>
    public Task<IReadOnlyList<string>> GetApiRoleNamesOfUser(Guid userId, Guid clientId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Deletes an API Role. Its assignments to Users and Groups are deleted with it.
    /// </summary>
    /// <param name="apiRole">The tracked API Role to delete.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the API Role is deleted.</returns>
    public Task DeleteApiRole(ApiRole apiRole, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves all changes made to tracked API Roles.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes are saved.</returns>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
