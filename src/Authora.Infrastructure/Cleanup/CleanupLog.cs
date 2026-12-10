// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Infrastructure.Cleanup;

/// <summary>
///     Log messages of the cleanup of expired data.
/// </summary>
internal static partial class CleanupLog
{
    [LoggerMessage(EventId = 8001, Level = LogLevel.Information, Message = "Deleted {AuthorizationCodes} Authorization Codes, {AccessTokens} Access Tokens, {RefreshTokens} Refresh Tokens, {Grants} Grants, {Sessions} Sessions and {LinkTokens} email link tokens that expired or were revoked before {Cutoff:O}.")]
    public static partial void ExpiredDataDeleted(
        this ILogger logger,
        int authorizationCodes,
        int accessTokens,
        int refreshTokens,
        int grants,
        int sessions,
        int linkTokens,
        DateTime cutoff);

    [LoggerMessage(EventId = 8005, Level = LogLevel.Information, Message = "Deleted {PendingSignIns} pending sign-ins that expired before {Now:O}.")]
    public static partial void PendingSignInsDeleted(this ILogger logger, int pendingSignIns, DateTime now);

    [LoggerMessage(EventId = 8006, Level = LogLevel.Information, Message = "Deleted {PasskeyChallenges} passkey challenges that expired before {Now:O}.")]
    public static partial void PasskeyChallengesDeleted(this ILogger logger, int passkeyChallenges, DateTime now);

    [LoggerMessage(EventId = 8007, Level = LogLevel.Information, Message = "Deleted {PushedRequests} pushed authorization requests that expired before {Now:O} or were used.")]
    public static partial void PushedAuthorizationRequestsDeleted(this ILogger logger, int pushedRequests, DateTime now);

    [LoggerMessage(EventId = 8008, Level = LogLevel.Information, Message = "Deleted {DpopProofs} records of used DPoP proofs that expired before {Now:O}.")]
    public static partial void DpopProofsDeleted(this ILogger logger, int dpopProofs, DateTime now);

    [LoggerMessage(EventId = 8011, Level = LogLevel.Information, Message = "Deleted {WebhookDeliveries} delivered or given up webhook deliveries that finished before {Cutoff:O}.")]
    public static partial void WebhookDeliveriesDeleted(this ILogger logger, int webhookDeliveries, DateTime cutoff);

    [LoggerMessage(EventId = 8003, Level = LogLevel.Information, Message = "Deleted {AuditEvents} audit events that occurred before {Cutoff:O}.")]
    public static partial void AuditEventsDeleted(this ILogger logger, int auditEvents, DateTime cutoff);

    [LoggerMessage(EventId = 8004, Level = LogLevel.Information, Message = "The hash chain of the audit log starts at Sequence {FirstSequence} after deleting the events before {Cutoff:O}.")]
    public static partial void AuditChainTruncated(this ILogger logger, long firstSequence, DateTime cutoff);

    [LoggerMessage(EventId = 8010, Level = LogLevel.Information, Message = "Deleted {SigningKeys} signing keys that were removed from the JWKS before {Cutoff:O}.")]
    public static partial void SigningKeysDeleted(this ILogger logger, int signingKeys, DateTime cutoff);

    [LoggerMessage(EventId = 8009,Level = LogLevel.Information, Message = "The cleanup of expired data was skipped, because another instance is running it.")]
    public static partial void CleanupSkipped(this ILogger logger);

    [LoggerMessage(EventId = 8002,Level = LogLevel.Error, Message = "The cleanup of expired data failed. It is retried with the next run.")]
    public static partial void CleanupFailed(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 8012, Level = LogLevel.Information, Message = "Deleted {Count} known browsers that expired before {Now}.")]
    public static partial void KnownDevicesDeleted(this ILogger logger, int count, DateTime now);

    [LoggerMessage(EventId = 8013, Level = LogLevel.Information, Message = "Deleted {Count} codes to sign in that expired before {Cutoff:O}.")]
    public static partial void EmailSignInCodesDeleted(this ILogger logger, int count, DateTime cutoff);

    [LoggerMessage(EventId = 8014, Level = LogLevel.Information, Message = "Deleted {Registrations} registrations that expired before {Now:O} and {Emails} records of registration emails older than an hour.")]
    public static partial void RegistrationsDeleted(this ILogger logger, int registrations, int emails, DateTime now);
}
