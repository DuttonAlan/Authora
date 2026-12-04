// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Abstractions;

/// <summary>
///     Defines a contract for operations on pushed authorization requests (RFC 9126).
/// </summary>
public interface IPushedAuthorizationRequestRepository
{
    /// <summary>
    ///     Create a new pushed authorization request.
    /// </summary>
    /// <param name="request">The pushed authorization request to create.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the request is saved.</returns>
    public Task CreatePushedAuthorizationRequest(PushedAuthorizationRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Get a pushed authorization request by the hash of its <c>request_uri</c>. The request is not tracked.
    /// </summary>
    /// <param name="requestUriHash">The hash of the <c>request_uri</c>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The pushed authorization request, or null if no request has this reference.</returns>
    public Task<PushedAuthorizationRequest?> GetPushedAuthorizationRequestByHash(SecretHash requestUriHash, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Records the first use of the reference in a single atomic update, and lets it last until
    ///     <paramref name="expiresAt"/>. Does nothing if it was already used, has expired or was consumed.
    /// </summary>
    /// <param name="id">Id of the pushed authorization request.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="expiresAt">The new point in time (UTC) when the request expires.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the update is saved.</returns>
    public Task StartInteraction(Guid id, DateTime now, DateTime expiresAt, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Marks a pushed authorization request as consumed in a single atomic update, unless it was already consumed
    ///     or has expired.
    /// </summary>
    /// <remarks>
    ///     Of several concurrent requests with the same reference, exactly one succeeds.
    /// </remarks>
    /// <param name="id">Id of the pushed authorization request.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>True if this call consumed the request, false if it was already consumed or has expired.</returns>
    public Task<bool> TryConsume(Guid id, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Begins a transaction, or joins the one already running, so that consuming the request and saving the
    ///     authorization response it led to are committed together.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The transaction.</returns>
    public Task<ITransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
