// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Abstractions;

/// <summary>
///     Encrypts the secrets of webhooks. Unlike Client Secrets they must be readable, because Authora signs with them.
/// </summary>
public interface IWebhookSecretProtector
{
    /// <summary>
    ///     Encrypts a secret.
    /// </summary>
    /// <param name="secret">The secret in plain text.</param>
    /// <returns>The encrypted secret as text.</returns>
    public string Protect(string secret);

    /// <summary>
    ///     Decrypts a secret.
    /// </summary>
    /// <param name="protectedSecret">The encrypted secret.</param>
    /// <returns>The secret in plain text, or null if it cannot be decrypted, e.g. because the key ring was lost.</returns>
    public string? Unprotect(string protectedSecret);
}
