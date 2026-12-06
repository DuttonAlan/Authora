// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Abstractions;

/// <summary>
///     Loads the signing keys of <see cref="ISigningKeyProvider"/> again right away, e.g. after an administrator
///     changed them, instead of at the next scheduled reload.
/// </summary>
public interface ISigningKeyReloader
{
    /// <summary>
    ///     Loads the keys again. Other instances load them at their next scheduled reload.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the keys are loaded.</returns>
    public Task ReloadAsync(CancellationToken cancellationToken = default);
}
