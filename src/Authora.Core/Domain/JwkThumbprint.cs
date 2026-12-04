// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers.Text;

namespace Authora.Core.Domain;

/// <summary>
///     The JWK SHA-256 Thumbprint (RFC 7638) of a public key, Base64Url encoded without padding. DPoP (RFC 9449) binds
///     Access Tokens, Refresh Tokens and Authorization Codes to the key with this thumbprint (<c>cnf.jkt</c>,
///     <c>dpop_jkt</c>).
/// </summary>
public static class JwkThumbprint
{
    /// <summary>
    ///     Length of a thumbprint: 32 bytes of SHA-256, Base64Url encoded.
    /// </summary>
    public const int Length = 43;

    /// <summary>
    ///     Checks whether a value has the form of a thumbprint: 43 Base64Url characters.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns>True if the value can be a SHA-256 JWK Thumbprint.</returns>
    public static bool IsValid(string? value)
    {
        return value is { Length: Length } && Base64Url.IsValid(value, out var decodedLength) && decodedLength == 32;
    }

    /// <summary>
    ///     Throws when a value is not a thumbprint, see <see cref="IsValid(string?)"/>.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <param name="paramName">The name of the parameter.</param>
    /// <exception cref="ArgumentException">Thrown when the value is not a thumbprint.</exception>
    internal static void EnsureValid(string value, string paramName)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException("The value must be a SHA-256 JWK Thumbprint: 43 Base64Url characters.", paramName);
        }
    }
}
