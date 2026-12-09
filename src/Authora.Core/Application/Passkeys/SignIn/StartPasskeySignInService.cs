// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Core.Application.Passkeys.SignIn;

/// <summary>
///     The Service to start a sign-in with a passkey alone. The browser offers the passkeys it has for this site, so no
///     Email is needed and nothing about Users is revealed.
/// </summary>
/// <param name="policyRepository">The repository of the sign-in policy.</param>
/// <param name="challengeIssuer">Issues the challenge.</param>
/// <param name="relyingParty">Creates the options for the browser.</param>
public sealed class StartPasskeySignInService(
    ISignInPolicyRepository policyRepository,
    PasskeyChallengeIssuer challengeIssuer,
    IPasskeyRelyingParty relyingParty)
{
    /// <summary>
    ///     Creates the options for <c>navigator.credentials.get()</c>.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The options as JSON, or null if passkey sign-in is turned off.</returns>
    public async Task<string?> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!(await policyRepository.GetCurrent(cancellationToken)).PasskeyEnabled)
        {
            return null;
        }

        var challenge = await challengeIssuer.IssueForSignInAsync(cancellationToken);

        return relyingParty.CreateAuthenticationOptions(challenge, [], requireUserVerification: true);
    }
}
