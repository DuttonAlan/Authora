// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Abstractions;

/// <summary>
///     Represents a repository for <see cref="EmailSignInCode"/>s.
/// </summary>
public interface IEmailSignInCodeRepository
{
    /// <summary>
    ///     Saves a new code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the code is saved.</returns>
    public Task CreateCode(EmailSignInCode code, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Finds the code of a browser.
    /// </summary>
    /// <param name="tokenHash">Hash of the token in the cookie.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The code, or null.</returns>
    public Task<EmailSignInCode?> FindByTokenHash(SecretHash tokenHash, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Counts the codes sent to a User since a time, separately for known and other browsers.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="isKnownBrowser">Which browsers to count.</param>
    /// <param name="since">The time in UTC.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The number of codes.</returns>
    public Task<int> CountSentSince(Guid userId, bool isKnownBrowser, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Counts an attempt, before the code is compared, so concurrent requests cannot exceed the limit.
    /// </summary>
    /// <param name="id">Id of the code.</param>
    /// <param name="now">The current time in UTC.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="false"/> if the code was used, expired or tried too often.</returns>
    public Task<bool> TryCountAttempt(Guid id, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Uses the code up.
    /// </summary>
    /// <param name="id">Id of the code.</param>
    /// <param name="now">The current time in UTC.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="false"/> if another request did so first.</returns>
    public Task<bool> TryConsume(Guid id, DateTime now, CancellationToken cancellationToken = default);
}
