// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Defines a contract for the logos of Clients.
/// </summary>
public interface IClientLogoRepository
{
    /// <summary>
    ///     Get the logo of a Client.
    /// </summary>
    /// <param name="clientId">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The tracked logo, or null if the Client has none.</returns>
    public Task<ClientLogo?> GetLogo(Guid clientId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Get the logo of a Client without tracking it, to serve it.
    /// </summary>
    /// <param name="clientId">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The logo, or null if the Client has none.</returns>
    public Task<ClientLogo?> GetLogoAsNoTracking(Guid clientId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Get the version of the logo of a Client without loading the image.
    /// </summary>
    /// <param name="clientId">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The version, or null if the Client has no logo.</returns>
    public Task<string?> GetLogoVersion(Guid clientId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Adds a logo, which is saved with <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="logo">The logo.</param>
    public void AddLogo(ClientLogo logo);

    /// <summary>
    ///     Removes a logo, which is saved with <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="logo">The tracked logo.</param>
    public void RemoveLogo(ClientLogo logo);

    /// <summary>
    ///     Saves all changes made to logos.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes are saved.</returns>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
