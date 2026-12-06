// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;

using Microsoft.AspNetCore.DataProtection;

namespace Authora.Api.Security;

/// <summary>
///     Encrypts the secrets of webhooks with Data Protection, so Authora can sign with them and they are never stored in plain text.
/// </summary>
/// <param name="dataProtectionProvider">Provides the key ring of Data Protection.</param>
public sealed class DataProtectionWebhookSecretProtector(IDataProtectionProvider dataProtectionProvider) : IWebhookSecretProtector
{
    /// <summary>
    ///     The purpose of the protector. Changing it makes every stored secret unreadable.
    /// </summary>
    public const string Purpose = "Authora.Webhooks.Secret.v1";

    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector(Purpose);

    /// <inheritdoc/>
    public string Protect(string secret)
    {
        ArgumentNullException.ThrowIfNull(secret);

        return _protector.Protect(secret);
    }

    /// <inheritdoc/>
    public string? Unprotect(string protectedSecret)
    {
        ArgumentNullException.ThrowIfNull(protectedSecret);

        try
        {
            return _protector.Unprotect(protectedSecret);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            // The key is missing or revoked, or the value was changed.
            return null;
        }
    }
}
