// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Abstractions;

/// <summary>
///     Represents a repository for <see cref="PendingRegistration"/>s and the <see cref="RegistrationEmail"/>s sent.
/// </summary>
public interface IPendingRegistrationRepository
{
    /// <summary>
    ///     Starts a transaction and locks an Email until it ends, so that counting the emails of the last hour, checking
    ///     whether a User has the Email and creating the User run one after the other for that address. Joins the
    ///     transaction of the request if there is one.
    /// </summary>
    /// <param name="normalizedEmail">The normalized Email.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The transaction. Committing a joined transaction is left to its owner.</returns>
    public Task<ITransaction> BeginForEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Counts the registration emails sent to an address since a time.
    /// </summary>
    /// <param name="normalizedEmail">The normalized Email.</param>
    /// <param name="since">The time in UTC.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The number of emails.</returns>
    public Task<int> CountEmailsSentSince(string normalizedEmail, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Adds a record of a registration email, saved with the next <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="email">The record.</param>
    public void AddEmail(RegistrationEmail email);

    /// <summary>
    ///     Adds a request, saved with the next <see cref="SaveChangesAsync"/>.
    /// </summary>
    /// <param name="request">The request.</param>
    public void AddRequest(PendingRegistration request);

    /// <summary>
    ///     Finds a request by the hash of its token, also an expired one.
    /// </summary>
    /// <param name="tokenHash">Hash of the token of the link.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The request, untracked, or null.</returns>
    public Task<PendingRegistration?> FindByTokenHash(SecretHash tokenHash, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Deletes all requests for an Email at once.
    /// </summary>
    /// <param name="normalizedEmail">The normalized Email.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The number of deleted requests.</returns>
    public Task<int> DeleteRequestsForEmail(string normalizedEmail, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves the changes.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes are saved.</returns>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
