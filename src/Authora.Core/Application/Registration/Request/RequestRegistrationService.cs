// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Registration.Get;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.Registration.Request;

/// <summary>
///     The Service for a person to create their own account: the first step, which asks for a link to confirm the
///     address.
/// </summary>
/// <remarks>
///     The caller learns nothing about whether an account exists: the result is the same for every address, and the
///     request is only queued, without touching the database. <see cref="ProcessRegistrationRequestService"/> looks
///     up the address and sends either the link or the notice that an account exists in the background, so the
///     response time does not depend on the account or the mail server.
/// </remarks>
/// <param name="getRegistrationPolicyService">Tells whether registration is on.</param>
/// <param name="queue">Hands the request to the background processing.</param>
public sealed class RequestRegistrationService(
    GetRegistrationPolicyService getRegistrationPolicyService,
    IRegistrationRequestQueue queue)
{
    /// <summary>
    ///     Whether people can register now: registration is enabled and email delivery is configured.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the registration pages are offered.</returns>
    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => (await getRegistrationPolicyService.ExecuteAsync(cancellationToken)).IsAvailable;

    /// <summary>
    ///     Checks the input and queues the request. A link or a notice is sent later.
    /// </summary>
    /// <remarks>
    ///     A request is dropped while the queue is full; the queue logs that. Nothing is stored or counted for it.
    /// </remarks>
    /// <param name="email">The address.</param>
    /// <param name="firstName">The First Name.</param>
    /// <param name="lastName">The Last Name.</param>
    /// <param name="returnUrl">A local URL to continue at afterwards, already checked by the caller, or null.</param>
    /// <param name="language">The language of the registration page, e.g. <c>de</c>: the email is written in it, and the account keeps it. Null for the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the request is queued.</returns>
    /// <exception cref="DomainValidationException">Thrown when the address, a Name or the language is not valid. Says nothing about accounts.</exception>
    /// <exception cref="InvalidOperationException">Thrown when registration is not available. The caller checks this first.</exception>
    public async Task ExecuteAsync(
        string email,
        string firstName,
        string lastName,
        string? returnUrl,
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        if (!await IsAvailableAsync(cancellationToken))
        {
            throw new InvalidOperationException("Registration is not available.");
        }

        // The same rules as for the User created later, so the person learns about a typing error now.
        var user = User.CreateWithoutPassword(email, firstName, lastName);

        _ = queue.TryEnqueue(new QueuedRegistrationRequest(user.Email, user.FirstName, user.LastName, returnUrl, User.NormalizeLocale(language)));
    }
}
