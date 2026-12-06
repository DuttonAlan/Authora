// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Abstractions;

/// <summary>
///     Encrypts the private parts of the signing keys Authora generates, for storage in the database.
/// </summary>
/// <remarks>
///     Implemented with ASP.NET Core Data Protection under a purpose of its own, like <see cref="ITotpSecretProtector"/>,
///     so the key ring is part of every backup: without it, no stored signing key can be decrypted, and Authora generates
///     a new one that every Client has to fetch from the JWKS.
/// </remarks>
public interface ISigningKeyProtector
{
    /// <summary>
    ///     Encrypts a private key.
    /// </summary>
    /// <param name="privateKey">The private key (PKCS#8).</param>
    /// <returns>The encrypted key as text.</returns>
    public string Protect(byte[] privateKey);

    /// <summary>
    ///     Decrypts a private key.
    /// </summary>
    /// <param name="protectedPrivateKey">The encrypted key.</param>
    /// <returns>The private key, or null if it cannot be decrypted, e.g. because the key ring was lost.</returns>
    public byte[]? Unprotect(string protectedPrivateKey);
}
