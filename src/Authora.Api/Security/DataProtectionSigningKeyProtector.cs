// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;

using Authora.Core.Abstractions;

using Microsoft.AspNetCore.DataProtection;

namespace Authora.Api.Security;

/// <summary>
///     Encrypts the private parts of the signing keys Authora generates with ASP.NET Core Data Protection, under a
///     purpose of its own, so no other protected value can be passed off as one.
/// </summary>
/// <remarks>
///     The keys are stored for a whole rotation interval plus the retention, much longer than any cookie. Data
///     Protection keeps retired keys to decrypt them, so the whole key ring (<c>Authora:DataProtection:KeysPath</c>, and
///     the certificate that encrypts it) must be kept and backed up. Without it, no stored key can be decrypted: Authora
///     then generates a new one, and every Client has to fetch the JWKS again.
/// </remarks>
/// <param name="dataProtectionProvider">The Data Protection of Authora.</param>
public sealed class DataProtectionSigningKeyProtector(IDataProtectionProvider dataProtectionProvider) : ISigningKeyProtector
{
    /// <summary>
    ///     The purpose of the protector. Changing it makes every stored key unreadable.
    /// </summary>
    public const string Purpose = "Authora.SigningKeys.v1";

    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector(Purpose);

    /// <inheritdoc/>
    public string Protect(byte[] privateKey)
    {
        ArgumentNullException.ThrowIfNull(privateKey);

        return Convert.ToBase64String(_protector.Protect(privateKey));
    }

    /// <inheritdoc/>
    public byte[]? Unprotect(string protectedPrivateKey)
    {
        ArgumentNullException.ThrowIfNull(protectedPrivateKey);

        try
        {
            return _protector.Unprotect(Convert.FromBase64String(protectedPrivateKey));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            // The key is missing or revoked, or the value was changed.
            return null;
        }
    }
}
