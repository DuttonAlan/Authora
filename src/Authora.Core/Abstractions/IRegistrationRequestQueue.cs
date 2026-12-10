// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Registration.Request;

namespace Authora.Core.Abstractions;

/// <summary>
///     Hands self-registrations to a background service, which runs <see cref="ProcessRegistrationRequestService"/>
///     for each.
/// </summary>
/// <remarks>
///     The page only queues the request, so its response time does not depend on whether an account has the Email:
///     looking up the address, storing the request and sending the email all happen later. Requests still queued when
///     the server stops are lost.
/// </remarks>
public interface IRegistrationRequestQueue
{
    /// <summary>
    ///     Queues a request.
    /// </summary>
    /// <param name="request">The request to process.</param>
    /// <returns><see langword="true"/> if the request was queued, <see langword="false"/> if the queue is full.</returns>
    public bool TryEnqueue(QueuedRegistrationRequest request);
}
