// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Authora.Core.Abstractions;
using Authora.Core.Application.OAuth.Dpop;

namespace Authora.Infrastructure.Security;

/// <summary>
///     Reads DPoP proofs (RFC 9449, Section 4.2) with the cryptography of .NET: a JWT whose header carries the public
///     key (<c>jwk</c>) that signed it.
/// </summary>
/// <remarks>
///     The key comes from the proof itself, so the signature only proves that the sender holds the private key of
///     that public key. The algorithm must fit the key (<c>ES256</c> with P-256, <c>ES384</c> with P-384,
///     <c>RS256</c> and <c>PS256</c> with RSA of 2048 to 8192 bits), so <c>none</c>, MAC algorithms and keys from
///     elsewhere (<c>kid</c>, <c>jku</c>, <c>x5c</c>) are never used.
/// </remarks>
public sealed class JwtDpopProofReader : IDpopProofReader
{
    /// <summary>
    ///     The <c>typ</c> header of DPoP proofs.
    /// </summary>
    public const string ProofType = "dpop+jwt";

    /// <summary>
    ///     Longest accepted proof. A proof with a 8192 bit RSA key and a long nonce stays well below.
    /// </summary>
    public const int MaxProofLength = 8192;

    /// <summary>
    ///     Longest accepted <c>jti</c>, <c>htm</c>, <c>htu</c>, <c>ath</c> or <c>nonce</c>.
    /// </summary>
    public const int MaxClaimLength = 2048;

    private const int MinRsaKeySize = 2048;

    private const int MaxRsaKeySize = 8192;

    // RFC 7517 and RFC 7518, Section 6: the members of private keys and of symmetric keys.
    private static readonly string[] PrivateKeyMembers = ["d", "p", "q", "dp", "dq", "qi", "oth", "k"];

    /// <inheritdoc/>
    public bool TryRead(
        string proof,
        [NotNullWhen(true)] out DpopProof? result,
        [NotNullWhen(false)] out string? error)
    {
        ArgumentNullException.ThrowIfNull(proof);

        result = null;

        if (proof.Length > MaxProofLength)
        {
            error = $"the proof is longer than {MaxProofLength} characters.";
            return false;
        }

        var parts = proof.Split('.');

        if (parts.Length != 3 || !Base64Url.IsValid(parts[0]) || !Base64Url.IsValid(parts[1]) || !Base64Url.IsValid(parts[2]))
        {
            error = "the proof is not a signed JWT.";
            return false;
        }

        try
        {
            using var header = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
            using var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));

            if (header.RootElement.ValueKind != JsonValueKind.Object || payload.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "the proof is not a signed JWT.";
                return false;
            }

            if (GetString(header.RootElement, "typ") != ProofType)
            {
                error = $"typ must be {ProofType}.";
                return false;
            }

            var algorithm = GetString(header.RootElement, "alg");

            if (algorithm is null || !DpopAlgorithms.All.Contains(algorithm))
            {
                error = $"alg must be one of {string.Join(", ", DpopAlgorithms.All)}.";
                return false;
            }

            if (!header.RootElement.TryGetProperty("jwk", out var jwk) || jwk.ValueKind != JsonValueKind.Object)
            {
                error = "the jwk header with the public key is missing.";
                return false;
            }

            if (PrivateKeyMembers.Any(member => jwk.TryGetProperty(member, out _)))
            {
                error = "the jwk header must contain only the public key.";
                return false;
            }

            var signingInput = Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}");
            var signature = Base64Url.DecodeFromChars(parts[2]);

            if (!TryVerify(algorithm, jwk, signingInput, signature, out var thumbprint, out error))
            {
                return false;
            }

            return TryReadClaims(payload.RootElement, thumbprint, algorithm, out result, out error);
        }
        catch (Exception exception) when (exception is JsonException or FormatException or CryptographicException)
        {
            error = "the proof is malformed.";
            return false;
        }
    }

    private static bool TryReadClaims(
        JsonElement claims,
        string thumbprint,
        string algorithm,
        [NotNullWhen(true)] out DpopProof? result,
        [NotNullWhen(false)] out string? error)
    {
        result = null;

        var id = GetString(claims, "jti");
        var method = GetString(claims, "htm");
        var uri = GetString(claims, "htu");

        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(method) || string.IsNullOrEmpty(uri))
        {
            error = "the claims jti, htm and htu are required.";
            return false;
        }

        if (!claims.TryGetProperty("iat", out var iat) || iat.ValueKind != JsonValueKind.Number || !iat.TryGetDouble(out var seconds))
        {
            error = "the claim iat is required as a number of seconds.";
            return false;
        }

        // Far outside any accepted window, and out of the range of DateTimeOffset. A NumericDate may have a fraction
        // (RFC 7519, Section 2), which is cut off.
        if (!double.IsFinite(seconds) || seconds is < 0 or > 253402300799)
        {
            error = "iat is too far in the past or the future. Check the clock of the Client.";
            return false;
        }

        var issuedAt = (long)seconds;

        var accessTokenHash = GetString(claims, "ath");
        var nonce = GetString(claims, "nonce");

        if (HasNonString(claims, "ath") || HasNonString(claims, "nonce"))
        {
            error = "the claims ath and nonce must be strings.";
            return false;
        }

        if (new[] { id, method, uri, accessTokenHash, nonce }.Any(value => value?.Length > MaxClaimLength))
        {
            error = $"a claim is longer than {MaxClaimLength} characters.";
            return false;
        }

        result = new DpopProof(
            thumbprint,
            algorithm,
            id,
            method,
            uri,
            DateTimeOffset.FromUnixTimeSeconds(issuedAt).UtcDateTime,
            accessTokenHash,
            nonce);
        error = null;

        return true;
    }

    private static bool TryVerify(
        string algorithm,
        JsonElement jwk,
        byte[] signingInput,
        byte[] signature,
        [NotNullWhen(true)] out string? thumbprint,
        [NotNullWhen(false)] out string? error)
    {
        thumbprint = null;
        var keyType = GetString(jwk, "kty");

        if (algorithm is DpopAlgorithms.ES256 or DpopAlgorithms.ES384)
        {
            var (curveName, curve, hash, coordinateLength) = algorithm == DpopAlgorithms.ES256
                ? ("P-256", ECCurve.NamedCurves.nistP256, HashAlgorithmName.SHA256, 32)
                : ("P-384", ECCurve.NamedCurves.nistP384, HashAlgorithmName.SHA384, 48);

            var x = GetString(jwk, "x");
            var y = GetString(jwk, "y");

            if (keyType != "EC" || GetString(jwk, "crv") != curveName || x is null || y is null)
            {
                error = $"jwk must be an EC public key on {curveName} for {algorithm}.";
                return false;
            }

            var xBytes = Base64Url.DecodeFromChars(x);
            var yBytes = Base64Url.DecodeFromChars(y);

            if (xBytes.Length != coordinateLength || yBytes.Length != coordinateLength)
            {
                error = $"jwk must be an EC public key on {curveName} for {algorithm}.";
                return false;
            }

            // Importing checks that the point lies on the curve.
            using var ecdsa = ECDsa.Create(new ECParameters { Curve = curve, Q = new ECPoint { X = xBytes, Y = yBytes } });

            // JWS signatures are r and s concatenated (RFC 7518, Section 3.4), the default format of .NET.
            if (!ecdsa.VerifyData(signingInput, signature, hash))
            {
                error = "the signature does not match the jwk.";
                return false;
            }

            // RFC 7638, Section 3.2: the required members in lexicographic order, without whitespace.
            thumbprint = Thumbprint($"{{\"crv\":\"{curveName}\",\"kty\":\"EC\",\"x\":\"{Base64Url.EncodeToString(xBytes)}\",\"y\":\"{Base64Url.EncodeToString(yBytes)}\"}}");
            error = null;

            return true;
        }

        var n = GetString(jwk, "n");
        var e = GetString(jwk, "e");

        if (keyType != "RSA" || n is null || e is null)
        {
            error = $"jwk must be an RSA public key for {algorithm}.";
            return false;
        }

        var modulus = TrimLeadingZeros(Base64Url.DecodeFromChars(n));
        var exponent = TrimLeadingZeros(Base64Url.DecodeFromChars(e));

        if (modulus.Length * 8 < MinRsaKeySize || modulus.Length * 8 > MaxRsaKeySize || exponent.Length is 0 or > 8)
        {
            error = $"jwk must be an RSA public key of {MinRsaKeySize} to {MaxRsaKeySize} bits.";
            return false;
        }

        using var rsa = RSA.Create(new RSAParameters { Modulus = modulus, Exponent = exponent });

        var padding = algorithm == DpopAlgorithms.PS256 ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;

        if (!rsa.VerifyData(signingInput, signature, HashAlgorithmName.SHA256, padding))
        {
            error = "the signature does not match the jwk.";
            return false;
        }

        thumbprint = Thumbprint($"{{\"e\":\"{Base64Url.EncodeToString(exponent)}\",\"kty\":\"RSA\",\"n\":\"{Base64Url.EncodeToString(modulus)}\"}}");
        error = null;

        return true;
    }

    private static string Thumbprint(string canonicalJwk)
    {
        return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJwk)));
    }

    // RFC 7518, Section 6.3.1: n and e are unsigned big-endian integers without leading zero octets.
    private static byte[] TrimLeadingZeros(byte[] value)
    {
        var start = 0;

        while (start < value.Length - 1 && value[start] == 0)
        {
            start++;
        }

        return value[start..];
    }

    private static string? GetString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private static bool HasNonString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.String;
    }
}
