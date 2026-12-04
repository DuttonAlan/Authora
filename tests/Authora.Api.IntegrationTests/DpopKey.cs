// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     A key pair of a Client that uses DPoP (RFC 9449), which creates proofs like a Client library does, and can
///     break any part of them for the tests of invalid proofs.
/// </summary>
internal sealed class DpopKey : IDisposable
{
    private readonly ECDsa? _ecdsa;

    private readonly RSA? _rsa;

    private DpopKey(string algorithm, ECDsa? ecdsa, RSA? rsa)
    {
        Algorithm = algorithm;
        _ecdsa = ecdsa;
        _rsa = rsa;
        Thumbprint = Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(CanonicalJwk())));
    }

    /// <summary>
    ///     The <c>alg</c> of the proofs.
    /// </summary>
    public string Algorithm { get; }

    /// <summary>
    ///     The JWK Thumbprint (RFC 7638) of the public key, as <c>cnf.jkt</c> and <c>dpop_jkt</c>.
    /// </summary>
    public string Thumbprint { get; }

    /// <summary>
    ///     Creates a new key for an algorithm: ES256, ES384, RS256 or PS256.
    /// </summary>
    /// <param name="algorithm">The algorithm.</param>
    /// <returns>The key.</returns>
    public static DpopKey Create(string algorithm = "ES256")
    {
        return algorithm switch
        {
            "ES256" => new DpopKey(algorithm, ECDsa.Create(ECCurve.NamedCurves.nistP256), null),
            "ES384" => new DpopKey(algorithm, ECDsa.Create(ECCurve.NamedCurves.nistP384), null),
            "RS256" or "PS256" => new DpopKey(algorithm, null, RSA.Create(2048)),
            _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, "Unsupported algorithm.")
        };
    }

    /// <summary>
    ///     Creates a proof for a request to Authora.
    /// </summary>
    /// <param name="method">The <c>htm</c>.</param>
    /// <param name="path">The path below the Issuer, for <c>htu</c>.</param>
    /// <param name="accessToken">The Access Token for <c>ath</c>, or null.</param>
    /// <param name="nonce">The server nonce, or null.</param>
    /// <param name="change">Changes the header and the claims before signing, e.g. to break them.</param>
    /// <param name="signWith">Another key to sign with than the one in the header, or null.</param>
    /// <returns>The proof.</returns>
    public string CreateProof(
        string method,
        string path,
        string? accessToken = null,
        string? nonce = null,
        Action<JsonObject, JsonObject>? change = null,
        DpopKey? signWith = null)
    {
        var header = new JsonObject
        {
            ["typ"] = "dpop+jwt",
            ["alg"] = Algorithm,
            ["jwk"] = PublicJwk()
        };

        var claims = new JsonObject
        {
            ["jti"] = Guid.NewGuid().ToString(),
            ["htm"] = method,
            ["htu"] = AuthoraApiFactory.Issuer + path,
            ["iat"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        };

        if (accessToken is not null)
        {
            claims["ath"] = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(accessToken)));
        }

        if (nonce is not null)
        {
            claims["nonce"] = nonce;
        }

        change?.Invoke(header, claims);

        var signingInput = $"{Encode(header)}.{Encode(claims)}";
        var signature = (signWith ?? this).Sign(Encoding.ASCII.GetBytes(signingInput));

        return $"{signingInput}.{Base64Url.EncodeToString(signature)}";
    }

    /// <summary>
    ///     The public key as a JWK.
    /// </summary>
    /// <returns>The JWK.</returns>
    public JsonObject PublicJwk()
    {
        return JsonNode.Parse(CanonicalJwk())!.AsObject();
    }

    /// <summary>
    ///     The private key as a JWK, which must never be sent.
    /// </summary>
    /// <returns>The JWK with the private part.</returns>
    public JsonObject PrivateJwk()
    {
        var jwk = PublicJwk();

        jwk["d"] = _ecdsa is not null
            ? Base64Url.EncodeToString(_ecdsa.ExportParameters(includePrivateParameters: true).D)
            : Base64Url.EncodeToString(_rsa!.ExportParameters(includePrivateParameters: true).D);

        return jwk;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _ecdsa?.Dispose();
        _rsa?.Dispose();
    }

    private byte[] Sign(byte[] data)
    {
        return Algorithm switch
        {
            "ES256" => _ecdsa!.SignData(data, HashAlgorithmName.SHA256),
            "ES384" => _ecdsa!.SignData(data, HashAlgorithmName.SHA384),
            "RS256" => _rsa!.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
            _ => _rsa!.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)
        };
    }

    // RFC 7638, Section 3.2: the required members in lexicographic order, without whitespace.
    private string CanonicalJwk()
    {
        if (_ecdsa is not null)
        {
            var parameters = _ecdsa.ExportParameters(includePrivateParameters: false);
            var curve = Algorithm == "ES256" ? "P-256" : "P-384";

            return $"{{\"crv\":\"{curve}\",\"kty\":\"EC\",\"x\":\"{Base64Url.EncodeToString(parameters.Q.X)}\",\"y\":\"{Base64Url.EncodeToString(parameters.Q.Y)}\"}}";
        }

        var rsa = _rsa!.ExportParameters(includePrivateParameters: false);

        return $"{{\"e\":\"{Base64Url.EncodeToString(rsa.Exponent)}\",\"kty\":\"RSA\",\"n\":\"{Base64Url.EncodeToString(rsa.Modulus)}\"}}";
    }

    private static string Encode(JsonObject value)
    {
        return Base64Url.EncodeToString(Encoding.UTF8.GetBytes(value.ToJsonString()));
    }
}
