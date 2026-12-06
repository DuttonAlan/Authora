// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Api.Security;

/// <summary>
///     Log messages about the setup of Data Protection, which several instances must share.
/// </summary>
internal static partial class DataProtectionLog
{
    [LoggerMessage(EventId = 24001, Level = LogLevel.Warning, Message = "'Authora:DataProtection:KeysPath' is not set, so the Data Protection keys are kept in the home directory of this instance. Several instances behind a load balancer need one shared key directory, otherwise antiforgery tokens, DPoP nonces and the cookies of the admin interface and of external sign-ins fail on the other instances. A single instance works, but its keys must survive restarts.")]
    public static partial void DataProtectionKeysNotShared(this ILogger logger);
}
