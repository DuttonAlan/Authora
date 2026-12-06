// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Telemetry;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.OAuth.Dpop;

/// <summary>
///     Checks the DPoP proof (RFC 9449, Section 4.3) of a request to the token endpoint, the pushed authorization
///     request endpoint or a resource of Authora, and returns the thumbprint of its key.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="IDpopProofReader"/> checks the header and the signature. Here the proof is checked against the
///         request: <c>htm</c> is its method, <c>htu</c> its URI without query and fragment, built from the Issuer
///         so it works behind a reverse proxy, <c>iat</c> lies within <see cref="DpopOptions.ProofLifetime"/>,
///         <c>ath</c> is the hash of the Access Token at a resource, and with <see cref="DpopOptions.RequireNonce"/>
///         the <c>nonce</c> is valid.
///     </para>
///     <para>
///         Last, the proof is recorded in the database (<see cref="IDpopProofRepository"/>), so every proof is
///         accepted once, also across instances. A proof sent again is rejected, logged and audited, like a reused
///         Refresh Token.
///     </para>
/// </remarks>
/// <param name="proofReader">Parses the proof and checks its signature.</param>
/// <param name="proofRepository">Records accepted proofs to reject replays.</param>
/// <param name="nonceIssuer">Checks server nonces.</param>
/// <param name="secretHasher">Hashes the key and <c>jti</c> of recorded proofs.</param>
/// <param name="auditLog">The audit log to record replays.</param>
/// <param name="timeProvider">The TimeProvider to check <c>iat</c>.</param>
/// <param name="oauthOptions">The OAuth settings with the Issuer, from which <c>htu</c> is built.</param>
/// <param name="options">The DPoP settings.</param>
/// <param name="metrics">Counts replays.</param>
/// <param name="logger">The Logger to record rejected proofs.</param>
public sealed class DpopProofValidator(
    IDpopProofReader proofReader,
    IDpopProofRepository proofRepository,
    IDpopNonceIssuer nonceIssuer,
    ISecretHasher secretHasher,
    IAuditLog auditLog,
    TimeProvider timeProvider,
    IOptions<OAuthOptions> oauthOptions,
    IOptions<DpopOptions> options,
    AuthoraMetrics metrics,
    ILogger<DpopProofValidator> logger)
{
    /// <summary>
    ///     The path of the token endpoint below the Issuer.
    /// </summary>
    public const string TokenEndpointPath = "/oauth/token";

    /// <summary>
    ///     The path of the pushed authorization request endpoint below the Issuer.
    /// </summary>
    public const string PushedAuthorizationRequestEndpointPath = "/oauth/par";

    /// <summary>
    ///     The HTTP method of the token and pushed authorization request endpoints.
    /// </summary>
    public const string PostMethod = "POST";

    /// <summary>
    ///     Checks the proof of a request, if it has one.
    /// </summary>
    /// <param name="proofs">The values of the <c>DPoP</c> header; empty if it was not sent.</param>
    /// <param name="method">The HTTP method of the request, e.g. <c>POST</c>.</param>
    /// <param name="path">The path of the request below the Issuer, e.g. <c>/oauth/token</c>.</param>
    /// <param name="accessToken">At a resource: the Access Token the request carries, which <c>ath</c> must hash. Null at the token endpoint.</param>
    /// <param name="clientId">The Client that sends the request, for logs and the audit log.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The JWK Thumbprint of the proof's key, or null if the request has no proof.</returns>
    /// <exception cref="OAuthException">
    ///     Thrown with <see cref="OAuthErrors.InvalidDpopProof"/> when the proof is invalid or was used before, and
    ///     with <see cref="OAuthErrors.UseDpopNonce"/> when it lacks a valid nonce that is required.
    /// </exception>
    public async Task<string?> ValidateAsync(
        IReadOnlyList<string> proofs,
        string method,
        string path,
        string? accessToken,
        Guid clientId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proofs);
        ArgumentException.ThrowIfNullOrEmpty(method);
        ArgumentException.ThrowIfNullOrEmpty(path);

        if (proofs.Count == 0)
        {
            return null;
        }

        OAuthException Reject(string reason)
        {
            logger.DpopProofRejected(clientId, method, path, reason);

            return new OAuthException(OAuthErrors.InvalidDpopProof, $"The DPoP proof is invalid: {reason}");
        }

        // RFC 9449, Section 4.3: exactly one proof.
        if (proofs.Count > 1)
        {
            throw Reject("the DPoP header must be sent once.");
        }

        if (!proofReader.TryRead(proofs[0], out var proof, out var error))
        {
            throw Reject(error);
        }

        if (!string.Equals(proof.Method, method, StringComparison.Ordinal))
        {
            throw Reject("htm does not match the HTTP method of the request.");
        }

        if (!IsSameUri(proof.Uri, oauthOptions.Value.Issuer + path))
        {
            throw Reject("htu does not match the URI of the request.");
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var lifetime = options.Value.ProofLifetime;

        if (proof.IssuedAt < now - lifetime || proof.IssuedAt > now + lifetime)
        {
            throw Reject("iat is too far in the past or the future. Check the clock of the Client.");
        }

        if (accessToken is not null)
        {
            if (proof.AccessTokenHash is null)
            {
                throw Reject("ath is required with an Access Token.");
            }

            if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(proof.AccessTokenHash),
                Encoding.ASCII.GetBytes(HashAccessToken(accessToken))))
            {
                throw Reject("ath does not match the Access Token.");
            }
        }

        // Checked before the replay record, so the Client can send a new proof with the nonce.
        if (options.Value.RequireNonce && (proof.Nonce is null || !nonceIssuer.IsValid(proof.Nonce, now)))
        {
            logger.DpopNonceRequired(clientId, method, path);

            throw new OAuthException(OAuthErrors.UseDpopNonce, "The DPoP proof must contain the nonce of the DPoP-Nonce header.");
        }

        // Remembered as long as its iat is accepted. The hash covers the key, so two Clients' proofs never collide.
        var record = UsedDpopProof.Create(
            secretHasher.Hash($"{proof.JwkThumbprint}.{proof.Id}"),
            proof.IssuedAt + lifetime);

        if (!await proofRepository.TryRecord(record, cancellationToken))
        {
            logger.DpopProofReplayed(proof.JwkThumbprint, clientId, method, path);
            metrics.TokenReuseDetected(AuthoraMetrics.ReuseKinds.DpopProof);

            await auditLog.RecordNowAsync(
                AuditEntry.ForClient(
                    AuditEventTypes.OAuth.DpopProofReplayed,
                    clientId,
                    $"Key {proof.JwkThumbprint}, {method} {path}") with
                {
                    Outcome = AuditOutcome.Failed,
                    ClientId = clientId
                },
                cancellationToken);

            throw new OAuthException(OAuthErrors.InvalidDpopProof, "The DPoP proof is invalid: it was used before.");
        }

        return proof.JwkThumbprint;
    }

    /// <summary>
    ///     The <c>ath</c> of an Access Token: its SHA-256 hash, Base64Url encoded (RFC 9449, Section 4.2).
    /// </summary>
    /// <param name="accessToken">The Access Token.</param>
    /// <returns>The hash.</returns>
    public static string HashAccessToken(string accessToken)
    {
        ArgumentNullException.ThrowIfNull(accessToken);

        return Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(accessToken)));
    }

    /// <summary>
    ///     RFC 9449, Section 4.3: <c>htu</c> matches without query and fragment, after the normalization of RFC 3986,
    ///     Section 6.2.2 and 6.2.3: scheme and host in lower case, default port left out, percent-encoding normalized.
    /// </summary>
    private static bool IsSameUri(string proofUri, string requestUri)
    {
        if (!Uri.TryCreate(proofUri, UriKind.Absolute, out var proof)
            || !Uri.TryCreate(requestUri, UriKind.Absolute, out var request)
            || (proof.Scheme != Uri.UriSchemeHttps && proof.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        const UriComponents Components = UriComponents.SchemeAndServer | UriComponents.Path;

        return string.Equals(
            proof.GetComponents(Components, UriFormat.UriEscaped),
            request.GetComponents(Components, UriFormat.UriEscaped),
            StringComparison.Ordinal);
    }
}
