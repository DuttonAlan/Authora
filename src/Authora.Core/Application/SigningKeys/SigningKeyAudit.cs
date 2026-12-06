// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.SigningKeys;

/// <summary>
///     Records the lifecycle of the signing keys in the audit log, so every change has the same shape.
/// </summary>
internal static class SigningKeyAudit
{
    /// <summary>
    ///     Stages an event about a key; it is saved with the change.
    /// </summary>
    /// <param name="auditLog">The audit log.</param>
    /// <param name="type">The type, see <see cref="AuditEventTypes.SigningKeys"/>.</param>
    /// <param name="key">The key.</param>
    /// <param name="reason">The reason, see <see cref="SigningKeyChangeReason"/>.</param>
    /// <param name="details">Further details, or null.</param>
    public static void Record(IAuditLog auditLog, string type, ManagedSigningKey key, string reason, string? details = null)
    {
        auditLog.Record(new AuditEntry(
            type,
            AuditTargetTypes.SigningKey,
            key.KeyId,
            details is null ? $"Reason {reason}" : $"Reason {reason}; {details}"));
    }
}
