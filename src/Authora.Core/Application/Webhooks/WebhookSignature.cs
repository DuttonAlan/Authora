// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;
using System.Text;

namespace Authora.Core.Application.Webhooks;

/// <summary>
///     Creates and signs the secrets of webhooks, following Standard Webhooks (https://www.standardwebhooks.com/): the
///     secret is <c>whsec_</c> and the base64 of the key, the signature is the base64 HMAC-SHA256 over
///     <c>{webhook-id}.{webhook-timestamp}.{body}</c>, sent as <c>webhook-signature: v1,&lt;signature&gt;</c>.
/// </summary>
public static class WebhookSignature
{
    /// <summary>
    ///     The prefix of every secret.
    /// </summary>
    public const string SecretPrefix = "whsec_";

    /// <summary>
    ///     Length of the key in bytes.
    /// </summary>
    public const int KeyLength = 32;

    /// <summary>
    ///     Creates a new random secret.
    /// </summary>
    /// <returns>The secret in plain text, to be shown once.</returns>
    public static string GenerateSecret()
    {
        return SecretPrefix + Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyLength));
    }

    /// <summary>
    ///     Creates the value of the <c>webhook-signature</c> header: one signature per secret, separated by spaces, so a
    ///     receiver accepts the message while a rotated secret is still valid.
    /// </summary>
    /// <param name="secrets">The secrets in plain text.</param>
    /// <param name="messageId">The <c>webhook-id</c>.</param>
    /// <param name="timestamp">The <c>webhook-timestamp</c>, seconds since the Unix epoch.</param>
    /// <param name="body">The body as sent.</param>
    /// <returns>The header value.</returns>
    public static string CreateSignatureHeader(IEnumerable<string> secrets, string messageId, long timestamp, ReadOnlySpan<byte> body)
    {
        ArgumentException.ThrowIfNullOrEmpty(messageId);

        var signedContent = Encoding.UTF8.GetBytes(messageId + "." + timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
        var content = new byte[signedContent.Length + body.Length];
        signedContent.CopyTo(content, 0);
        body.CopyTo(content.AsSpan(signedContent.Length));

        var signatures = new List<string>();

        foreach (var secret in secrets)
        {
            if (!secret.StartsWith(SecretPrefix, StringComparison.Ordinal))
            {
                throw new ArgumentException("A webhook secret must start with the prefix whsec_.", nameof(secrets));
            }

            var key = Convert.FromBase64String(secret[SecretPrefix.Length..]);

            signatures.Add("v1," + Convert.ToBase64String(HMACSHA256.HashData(key, content)));
        }

        return string.Join(' ', signatures);
    }
}
