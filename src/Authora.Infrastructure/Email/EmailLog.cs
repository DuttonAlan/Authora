// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Email;

using Microsoft.Extensions.Logging;

namespace Authora.Infrastructure.Email;

/// <summary>
///     Log messages of email delivery. Addresses, content and SMTP credentials are never logged.
/// </summary>
internal static partial class EmailLog
{
    [LoggerMessage(EventId = 14001, Level = LogLevel.Information, Message = "Email delivery is enabled through {Host}:{Port} with TLS mode {TlsMode}.")]
    public static partial void EmailEnabled(this ILogger logger, string host, int port, SmtpTlsMode tlsMode);

    [LoggerMessage(EventId = 14002, Level = LogLevel.Information, Message = "Email delivery is disabled, because 'Authora:Email:Host' is not set. Features that send email are not available.")]
    public static partial void EmailDisabled(this ILogger logger);

    [LoggerMessage(EventId = 14003, Level = LogLevel.Information, Message = "The SMTP server accepted email {MessageId}.")]
    public static partial void EmailSent(this ILogger logger, string messageId);

    // Without the exception: its message can quote the server's reply, which may contain addresses.
    [LoggerMessage(EventId = 14004, Level = LogLevel.Error, Message = "Email {MessageId} could not be sent through {Host}:{Port}: {Reason}.")]
    public static partial void EmailFailed(this ILogger logger, string messageId, string host, int port, string reason);

    [LoggerMessage(EventId = 14006, Level = LogLevel.Warning, Message = "Closing the connection after email {MessageId} failed: {Reason}. The server had already accepted the email.")]
    public static partial void EmailDisconnectFailed(this ILogger logger, string messageId, string reason);

    [LoggerMessage(EventId = 14005, Level = LogLevel.Warning, Message = "Email delivery is unencrypted (TLS mode None). Links and SMTP credentials travel in plain text.")]
    public static partial void EmailUnencrypted(this ILogger logger);

    [LoggerMessage(EventId = 14021, Level = LogLevel.Error, Message = "The email queue is full ({Capacity} emails). The email \"{Subject}\" is not sent.")]
    public static partial void EmailQueueFull(this ILogger logger, int capacity, string subject);

    // Only the message: the inner SMTP error can quote addresses, see SmtpEmailSender.
    [LoggerMessage(EventId = 14022, Level = LogLevel.Error, Message = "The queued email \"{Subject}\" could not be sent: {Reason}")]
    public static partial void QueuedEmailFailed(this ILogger logger, string subject, string reason);

    [LoggerMessage(EventId = 14023, Level = LogLevel.Warning, Message = "{Count} queued emails were not sent, because the shutdown timeout passed before the queue was empty.")]
    public static partial void QueuedEmailsDropped(this ILogger logger, int count);

    [LoggerMessage(EventId = 14024, Level = LogLevel.Error, Message = "The queue of password reset requests is full ({Capacity} requests). The request is dropped.")]
    public static partial void PasswordResetQueueFull(this ILogger logger, int capacity);

    [LoggerMessage(EventId = 14025, Level = LogLevel.Error, Message = "A queued password reset request failed and is not retried.")]
    public static partial void QueuedPasswordResetFailed(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 14026, Level = LogLevel.Warning, Message = "{Count} queued password reset requests were not handled, because the shutdown timeout passed before the queue was empty.")]
    public static partial void QueuedPasswordResetsDropped(this ILogger logger, int count);

    [LoggerMessage(EventId = 14027, Level = LogLevel.Information, Message = "The server is stopping. Sending the {Count} queued emails first.")]
    public static partial void DrainingEmails(this ILogger logger, int count);

    [LoggerMessage(EventId = 14028, Level = LogLevel.Information, Message = "The server is stopping. Handling the {Count} queued password reset requests first.")]
    public static partial void DrainingPasswordResets(this ILogger logger, int count);

    [LoggerMessage(EventId = 14029, Level = LogLevel.Error, Message = "The email \"{Subject}\" is not sent, because the server is stopping and the email queue is closed.")]
    public static partial void EmailQueueClosed(this ILogger logger, string subject);

    [LoggerMessage(EventId = 14030, Level = LogLevel.Error, Message = "A password reset request is dropped, because the server is stopping and its queue is closed.")]
    public static partial void PasswordResetQueueClosed(this ILogger logger);

    [LoggerMessage(EventId = 14031, Level = LogLevel.Error, Message = "The queue of registration requests is full ({Capacity} requests). The request is dropped.")]
    public static partial void RegistrationQueueFull(this ILogger logger, int capacity);

    [LoggerMessage(EventId = 14032, Level = LogLevel.Error, Message = "A queued registration request failed and is not retried.")]
    public static partial void QueuedRegistrationFailed(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 14033, Level = LogLevel.Warning, Message = "{Count} queued registration requests were not handled, because the shutdown timeout passed before the queue was empty.")]
    public static partial void QueuedRegistrationsDropped(this ILogger logger, int count);

    [LoggerMessage(EventId = 14034, Level = LogLevel.Information, Message = "The server is stopping. Handling the {Count} queued registration requests first.")]
    public static partial void DrainingRegistrations(this ILogger logger, int count);

    [LoggerMessage(EventId = 14035, Level = LogLevel.Error, Message = "A registration request is dropped, because the server is stopping and its queue is closed.")]
    public static partial void RegistrationQueueClosed(this ILogger logger);
}
