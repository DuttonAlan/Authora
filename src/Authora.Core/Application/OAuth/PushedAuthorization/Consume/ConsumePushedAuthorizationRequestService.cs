// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.OAuth.PushedAuthorization.Consume;

/// <summary>
///     The Service to consume a pushed authorization request (RFC 9126) before an error is sent to the Client in the
///     authorization response, e.g. <c>access_denied</c>. Issuing a code consumes it in
///     <see cref="Authorize.IssueAuthorizationCodeService"/> instead.
/// </summary>
/// <param name="pushedAuthorizationRequestRepository">An Instance of a IPushedAuthorizationRequestRepository to consume the request.</param>
/// <param name="timeProvider">The TimeProvider for the point in time of the consumption.</param>
/// <param name="logger">The Logger to record a reference that was already used.</param>
public sealed class ConsumePushedAuthorizationRequestService(
    IPushedAuthorizationRequestRepository pushedAuthorizationRequestRepository,
    TimeProvider timeProvider,
    ILogger<ConsumePushedAuthorizationRequestService> logger)
{
    /// <summary>
    ///     Consumes the pushed authorization request, so its reference cannot be used again.
    /// </summary>
    /// <param name="id">Id of the pushed authorization request.</param>
    /// <param name="clientId">The client_id of the Client that pushed it, for the log.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>True if this call consumed it, false if it was already used for another response or has expired.</returns>
    public async Task<bool> ExecuteAsync(Guid id, string clientId, CancellationToken cancellationToken = default)
    {
        var consumed = await pushedAuthorizationRequestRepository.TryConsume(id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);

        if (!consumed)
        {
            logger.RequestUriRejected(clientId, "was already used or has expired");
        }

        return consumed;
    }
}
