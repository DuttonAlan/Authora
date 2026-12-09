// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.SignInPolicies;

/// <summary>
///     Log messages for changes to the sign-in policy.
/// </summary>
internal static partial class SignInPolicyLog
{
    [LoggerMessage(EventId = 28001, Level = LogLevel.Information, Message = "The sign-in policy was changed: {Policy}.")]
    public static partial void SignInPolicyUpdated(this ILogger logger, string policy);

    [LoggerMessage(EventId = 28002, Level = LogLevel.Warning, Message = "The sign-in policy was changed by the command recover-admin, so the administrator can sign in with a password: {Policy}.")]
    public static partial void SignInPolicyRecovered(this ILogger logger, string policy);
}
