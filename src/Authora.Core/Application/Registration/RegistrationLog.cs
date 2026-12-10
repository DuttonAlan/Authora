// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Registration;

/// <summary>
///     Log messages for self-registration. Requests and their emails are only logged, never audited: anyone can send
///     them without signing in. Neither tokens nor addresses are logged.
/// </summary>
internal static partial class RegistrationLog
{
    [LoggerMessage(EventId = 29001, Level = LogLevel.Information, Message = "The registration policy was changed: {Policy}.")]
    public static partial void RegistrationPolicyUpdated(this ILogger logger, string policy);

    [LoggerMessage(EventId = 29002, Level = LogLevel.Information, Message = "Sent a link to confirm registration request {RequestId}, valid until {ExpiresAt:O}.")]
    public static partial void RegistrationLinkSent(this ILogger logger, Guid requestId, DateTime expiresAt);

    [LoggerMessage(EventId = 29003, Level = LogLevel.Information, Message = "A registration was requested for the Email of User {UserId}. Sent the notice that the account exists instead of a link.")]
    public static partial void AlreadyRegisteredNoticeSent(this ILogger logger, Guid userId);

    [LoggerMessage(EventId = 29004, Level = LogLevel.Warning, Message = "A registration email was not sent: {Reason}.")]
    public static partial void RegistrationEmailNotSent(this ILogger logger, string reason);

    [LoggerMessage(EventId = 29005, Level = LogLevel.Information, Message = "User {UserId} registered themselves (waiting for approval: {PendingApproval}).")]
    public static partial void UserRegistered(this ILogger logger, Guid userId, bool pendingApproval);

    [LoggerMessage(EventId = 29006, Level = LogLevel.Warning, Message = "A registration link was rejected: {Reason}.")]
    public static partial void RegistrationRejected(this ILogger logger, string reason);

    [LoggerMessage(EventId = 29007, Level = LogLevel.Information, Message = "User {UserId} was approved.")]
    public static partial void UserApproved(this ILogger logger, Guid userId);

    [LoggerMessage(EventId = 29008, Level = LogLevel.Warning, Message = "The email that tells User {UserId} about the approval was not queued, because the email queue is full.")]
    public static partial void ApprovalEmailNotQueued(this ILogger logger, Guid userId);

    [LoggerMessage(EventId = 29009, Level = LogLevel.Information, Message = "A registration request was not stored, because registration was turned off meanwhile.")]
    public static partial void RegistrationNoLongerAvailable(this ILogger logger);
}
