// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.SigningKeys;

/// <summary>
///     Log messages of the signing keys Authora manages itself. Key material is never logged, only the <c>kid</c>.
/// </summary>
internal static partial class SigningKeyLog
{
    [LoggerMessage(EventId = 25001, Level = LogLevel.Information, Message = "Generated signing key {KeyId}, which signs from {ActivatesAt:O} ({Reason}).")]
    public static partial void SigningKeyCreated(this ILogger logger, string keyId, DateTime activatesAt, string reason);

    [LoggerMessage(EventId = 25002, Level = LogLevel.Information, Message = "Signing key {KeyId} signs from now on ({Reason}).")]
    public static partial void SigningKeyActivated(this ILogger logger, string keyId, string reason);

    [LoggerMessage(EventId = 25003, Level = LogLevel.Information, Message = "Signing key {KeyId} was retired; it stays published until {RemovesAt:O} ({Reason}).")]
    public static partial void SigningKeyRetired(this ILogger logger, string keyId, DateTime removesAt, string reason);

    [LoggerMessage(EventId = 25004, Level = LogLevel.Information, Message = "Signing key {KeyId} was removed from the JWKS and its private key deleted.")]
    public static partial void SigningKeyRemoved(this ILogger logger, string keyId);

    [LoggerMessage(EventId = 25005, Level = LogLevel.Warning, Message = "Signing key {KeyId} was revoked and removed from the JWKS. It was {State}.")]
    public static partial void SigningKeyRevoked(this ILogger logger, string keyId, SigningKeyState state);

    [LoggerMessage(EventId = 25006, Level = LogLevel.Error, Message = "The active signing key {KeyId} cannot be decrypted with the Data Protection keys of this instance, so a new key signs from now on. Were the Data Protection keys lost, or do the instances use different key directories? Clients must fetch the JWKS again to validate the new tokens.")]
    public static partial void SigningKeyReplacedAfterDecryptionFailure(this ILogger logger, string keyId);
}
