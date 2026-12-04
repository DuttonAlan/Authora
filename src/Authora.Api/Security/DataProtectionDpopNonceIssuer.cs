// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;

using Authora.Core.Abstractions;

using Microsoft.AspNetCore.DataProtection;

namespace Authora.Api.Security;

/// <summary>
///     Issues the server nonces of DPoP (RFC 9449, Section 8) as the number of the current time window, protected with
///     ASP.NET Core Data Protection under a purpose of its own.
/// </summary>
/// <remarks>
///     Nothing is stored: any instance that shares the Data Protection key ring (<c>Authora:DataProtection</c>) can
///     read the window of a nonce, and accepts it during that window and the next. A nonce cannot be computed in
///     advance without the key ring, so proofs cannot be made for later windows. The nonce of a window is created once
///     per instance and reused, so Clients see a new one only when the window changes.
/// </remarks>
/// <param name="dataProtectionProvider">The Data Protection of Authora.</param>
public sealed class DataProtectionDpopNonceIssuer(IDataProtectionProvider dataProtectionProvider) : IDpopNonceIssuer
{
    /// <summary>
    ///     The purpose of the protector, so no other protected value can be passed off as a nonce.
    /// </summary>
    public const string Purpose = "Authora.Dpop.Nonce.v1";

    /// <summary>
    ///     Length of a time window. A nonce is accepted for one to two windows.
    /// </summary>
    public static readonly TimeSpan WindowLength = TimeSpan.FromMinutes(5);

    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector(Purpose);

    private CachedNonce? _current;

    /// <inheritdoc/>
    public string GetCurrent(DateTime now)
    {
        var window = GetWindow(now);
        var cached = _current;

        if (cached is not null && cached.Window == window)
        {
            return cached.Nonce;
        }

        var payload = new byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(payload, window);

        var nonce = Base64Url.EncodeToString(_protector.Protect(payload));
        _current = new CachedNonce(window, nonce);

        return nonce;
    }

    /// <inheritdoc/>
    public bool IsValid(string nonce, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(nonce);

        if (!Base64Url.IsValid(nonce))
        {
            return false;
        }

        try
        {
            var payload = _protector.Unprotect(Base64Url.DecodeFromChars(nonce));

            if (payload.Length != sizeof(long))
            {
                return false;
            }

            var window = BinaryPrimitives.ReadInt64BigEndian(payload);
            var current = GetWindow(now);

            return window == current || window == current - 1;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            // Not issued by Authora, changed, or protected with a key that is no longer in the key ring.
            return false;
        }
    }

    private static long GetWindow(DateTime now)
    {
        return now.Ticks / WindowLength.Ticks;
    }

    private sealed record CachedNonce(long Window, string Nonce);
}
