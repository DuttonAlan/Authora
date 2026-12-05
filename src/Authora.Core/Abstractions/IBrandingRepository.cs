// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;

namespace Authora.Core.Abstractions;

/// <summary>
///     Defines a contract for the Branding, of which there is at most one.
/// </summary>
/// <remarks>
///     The Branding is changed by loading it tracked via <see cref="GetBranding"/>, or adding the default via
///     <see cref="AddBranding"/> if none was saved yet, changing it through its methods and calling
///     <see cref="SaveChangesAsync"/>.
/// </remarks>
public interface IBrandingRepository
{
    /// <summary>
    ///     Get the Branding.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The tracked Branding, or null if none was saved yet.</returns>
    public Task<Branding?> GetBranding(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Get the Branding without tracking it, e.g. to show it.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The Branding, or null if none was saved yet.</returns>
    public Task<Branding?> GetBrandingAsNoTracking(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Adds the Branding, which is saved with <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="branding">The Branding to add.</param>
    public void AddBranding(Branding branding);

    /// <summary>
    ///     Saves all changes made to the Branding.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes are saved.</returns>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
