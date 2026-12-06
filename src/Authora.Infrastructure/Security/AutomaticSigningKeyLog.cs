// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Infrastructure.Security;

/// <summary>
///     Log messages of the instances that load and maintain the signing keys Authora manages itself. Key material is
///     never logged, only the <c>kid</c>. The changes of the keys are logged by the Core (25001 – 25006).
/// </summary>
internal static partial class AutomaticSigningKeyLog
{
    [LoggerMessage(EventId = 25011, Level = LogLevel.Information, Message = "Tokens are signed with key {KeyId}. {PublishedKeys} key(s) are published in the JWKS.")]
    public static partial void AutomaticSigningKeysLoaded(this ILogger logger, string keyId, int publishedKeys);

    [LoggerMessage(EventId = 25012, Level = LogLevel.Error, Message = "The private key of signing key {KeyId} cannot be decrypted with the Data Protection keys of this instance, so this instance cannot sign tokens. Check that every instance uses the same 'Authora:DataProtection:KeysPath' and certificate.")]
    public static partial void SigningKeyDecryptionFailed(this ILogger logger, string keyId);

    [LoggerMessage(EventId = 25013, Level = LogLevel.Error, Message = "The signing keys could not be loaded from the database. The previous keys stay in use until the next attempt.")]
    public static partial void SigningKeysLoadFailed(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 25014, Level = LogLevel.Error, Message = "The maintenance of the signing keys failed. It is retried with the next run.")]
    public static partial void SigningKeyMaintenanceFailed(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 25015, Level = LogLevel.Debug, Message = "The maintenance of the signing keys was skipped, because another instance holds the lock of the key set.")]
    public static partial void SigningKeyMaintenanceSkipped(this ILogger logger);

    [LoggerMessage(EventId = 25016, Level = LogLevel.Error, Message = "The key files of 'Authora:Oidc:AdditionalKeyPaths' could not be loaded. The previously loaded files stay published.")]
    public static partial void AdditionalKeyFilesLoadFailed(this ILogger logger, Exception exception);
}
