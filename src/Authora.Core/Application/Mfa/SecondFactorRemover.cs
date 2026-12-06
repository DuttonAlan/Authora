// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

namespace Authora.Core.Application.Mfa;

/// <summary>
///     Removes second factors together with the recovery codes that stand in for them.
/// </summary>
internal static class SecondFactorRemover
{
    /// <summary>
    ///     Stages the removal of the authenticator app, the recovery codes and all passkeys of a User. Call it inside
    ///     <see cref="IMfaRepository.BeginMfaChangeAsync"/>.
    /// </summary>
    /// <param name="mfaRepository">The repository of the authenticator app and the recovery codes.</param>
    /// <param name="passkeyRepository">The repository of the passkeys.</param>
    /// <param name="userId">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>What is removed, for the audit log, or null if the User has nothing to remove.</returns>
    public static async Task<string?> RemoveAllAsync(
        IMfaRepository mfaRepository,
        IPasskeyRepository passkeyRepository,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var authenticator = await mfaRepository.GetTotpAuthenticator(userId, cancellationToken);
        var codes = await mfaRepository.GetRecoveryCodes(userId, cancellationToken);
        var passkeys = await passkeyRepository.GetPasskeys(userId, cancellationToken);

        if (authenticator is null && codes.Count == 0 && passkeys.Count == 0)
        {
            return null;
        }

        var parts = new List<string>();

        if (authenticator is not null)
        {
            mfaRepository.RemoveTotpAuthenticator(authenticator);
            parts.Add(authenticator.IsConfirmed ? "Authenticator app" : "Unfinished setup of an authenticator app");
        }

        mfaRepository.RemoveRecoveryCodes(codes);
        passkeyRepository.RemovePasskeys(passkeys);

        parts.Add($"{codes.Count} recovery codes");
        parts.Add($"{passkeys.Count} passkeys");

        return $"{string.Join(", ", parts)} removed";
    }

    /// <summary>
    ///     Stages the removal of the recovery codes if a passkey that is being removed is the last second factor of the
    ///     User: they would stand in for nothing. Call it before the removal of the passkey is saved.
    /// </summary>
    /// <param name="mfaRepository">The repository of the authenticator app and the recovery codes.</param>
    /// <param name="passkeyRepository">The repository of the passkeys.</param>
    /// <param name="userId">Id of the User.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the removal is staged.</returns>
    public static async Task RemoveCodesWithLastPasskeyAsync(
        IMfaRepository mfaRepository,
        IPasskeyRepository passkeyRepository,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if ((await passkeyRepository.GetPasskeys(userId, cancellationToken)).Count <= 1
            && !await mfaRepository.HasConfirmedTotpAuthenticator(userId, cancellationToken))
        {
            mfaRepository.RemoveRecoveryCodes(await mfaRepository.GetRecoveryCodes(userId, cancellationToken));
        }
    }
}
