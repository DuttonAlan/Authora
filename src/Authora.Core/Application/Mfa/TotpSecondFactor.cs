// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.SecondFactors;
using Authora.Core.Domain;

namespace Authora.Core.Application.Mfa;

/// <summary>
///     The authenticator app as a second factor of the sign-in. A recovery code is accepted instead of a code of the
///     app; either way the Session records <c>otp</c>.
/// </summary>
/// <param name="mfaRepository">An Instance of a IMfaRepository to check whether the User set up an authenticator app.</param>
/// <param name="passkeyRepository">An Instance of a IPasskeyRepository to check whether the User has a passkey.</param>
/// <param name="verifier">Checks the code.</param>
public sealed class TotpSecondFactor(IMfaRepository mfaRepository, IPasskeyRepository passkeyRepository, MfaVerifier verifier) : ISecondFactor
{
    /// <summary>
    ///     The name of the factor shown to Users.
    /// </summary>
    public const string Name = "Authenticator app";

    /// <summary>
    ///     The name shown to Users who have recovery codes for their passkeys, but no authenticator app.
    /// </summary>
    public const string RecoveryCodeName = "Recovery code";

    /// <inheritdoc/>
    public string Method => AuthenticationMethods.OneTimeCode;

    /// <inheritdoc/>
    public string DisplayName => Name;

    /// <inheritdoc/>
    public async Task<string> GetDisplayNameAsync(Guid userId, CancellationToken cancellationToken = default)
        => await mfaRepository.HasConfirmedTotpAuthenticator(userId, cancellationToken) ? Name : RecoveryCodeName;

    /// <summary>
    ///     Also for Users who have only passkeys, while they have recovery codes left: the codes are entered in the same
    ///     form as those of the app, and count as the same method.
    /// </summary>
    /// <param name="userId">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the User can enter a code of the app or a recovery code.</returns>
    public async Task<bool> IsEnrolledAsync(Guid userId, CancellationToken cancellationToken = default)
        => await mfaRepository.HasConfirmedTotpAuthenticator(userId, cancellationToken)
            || (await passkeyRepository.HasPasskeys(userId, cancellationToken)
                && await mfaRepository.CountUnusedRecoveryCodes(userId, cancellationToken) > 0);

    /// <inheritdoc/>
    public async Task<string?> VerifyAsync(Guid userId, string response, CancellationToken cancellationToken = default)
        => await verifier.VerifyAsync(userId, response, cancellationToken) ? Method : null;
}
