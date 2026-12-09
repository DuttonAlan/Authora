// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.Account.EmailCode;

/// <summary>
///     The Service to ask for a code by email instead of entering a password.
/// </summary>
/// <param name="policyRepository">The repository of the sign-in policy.</param>
/// <param name="userRepository">The repository of the Users.</param>
/// <param name="issuer">Sends the code.</param>
/// <param name="emailSender">Tells whether emails can be sent.</param>
public sealed class RequestEmailCodeService(
    ISignInPolicyRepository policyRepository,
    IUserRepository userRepository,
    EmailCodeIssuer issuer,
    IEmailSender emailSender)
{
    /// <summary>
    ///     Sends a code, if a User with the verified Email can sign in.
    /// </summary>
    /// <param name="email">The Email as entered.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The token for the cookie of the browser, also if no code was sent; null if codes are turned off.</returns>
    public async Task<string?> ExecuteAsync(string email, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        if (!emailSender.IsEnabled || !(await policyRepository.GetCurrent(cancellationToken)).EmailCodeEnabled)
        {
            return null;
        }

        var user = await userRepository.GetUserByNormalizedEmail(User.Normalize(email), cancellationToken);

        return await issuer.IssueFirstStepAsync(user, cancellationToken);
    }
}
