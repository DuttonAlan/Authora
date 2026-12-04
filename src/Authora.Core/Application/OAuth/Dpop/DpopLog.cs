// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.OAuth.Dpop;

/// <summary>
///     Log messages of DPoP (RFC 9449). Keys appear only as their public thumbprint; proofs and nonces never.
/// </summary>
internal static partial class DpopLog
{
    [LoggerMessage(EventId = 22001, Level = LogLevel.Information, Message = "A DPoP proof for Client {ClientId} at {Method} {Path} was rejected: {Reason}")]
    public static partial void DpopProofRejected(this ILogger logger, Guid clientId, string method, string path, string reason);

    [LoggerMessage(EventId = 22002, Level = LogLevel.Warning, Message = "A DPoP proof of key {JwkThumbprint} for Client {ClientId} at {Method} {Path} was used again and rejected.")]
    public static partial void DpopProofReplayed(this ILogger logger, string jwkThumbprint, Guid clientId, string method, string path);

    [LoggerMessage(EventId = 22003, Level = LogLevel.Warning, Message = "The DPoP proof of Client {ClientId} was signed by key {JwkThumbprint}, but the {Binding} is bound to key {BoundJwkThumbprint}.")]
    public static partial void DpopKeyMismatch(this ILogger logger, Guid clientId, string? jwkThumbprint, string binding, string boundJwkThumbprint);

    [LoggerMessage(EventId = 22004, Level = LogLevel.Information, Message = "The DPoP proof for Client {ClientId} at {Method} {Path} had no valid nonce. A new nonce was sent.")]
    public static partial void DpopNonceRequired(this ILogger logger, Guid clientId, string method, string path);

    [LoggerMessage(EventId = 22005, Level = LogLevel.Information, Message = "Access Token {AccessTokenId} of Client {ClientId} was rejected: {Reason}")]
    public static partial void BoundAccessTokenRejected(this ILogger logger, Guid accessTokenId, Guid clientId, string reason);

    [LoggerMessage(EventId = 22006, Level = LogLevel.Information, Message = "Token request of Client {ClientId} was rejected, because the Client requires DPoP and sent no proof.")]
    public static partial void DpopRequired(this ILogger logger, Guid clientId);
}
