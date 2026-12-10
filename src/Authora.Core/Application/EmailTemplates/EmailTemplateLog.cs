// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.EmailTemplates;

/// <summary>
///     Log messages for the texts of the emails. The texts themselves are only in the audit log.
/// </summary>
internal static partial class EmailTemplateLog
{
    [LoggerMessage(EventId = 30001, Level = LogLevel.Information, Message = "The texts of the email {EmailType} were changed.")]
    public static partial void EmailTemplateUpdated(this ILogger logger, string emailType);

    [LoggerMessage(EventId = 30002, Level = LogLevel.Information, Message = "The texts of the email {EmailType} were reset to the built-in ones.")]
    public static partial void EmailTemplateReset(this ILogger logger, string emailType);

    [LoggerMessage(EventId = 30003, Level = LogLevel.Information, Message = "A test of the email {EmailType} was sent to User {UserId}.")]
    public static partial void TestEmailSent(this ILogger logger, string emailType, Guid userId);
}
