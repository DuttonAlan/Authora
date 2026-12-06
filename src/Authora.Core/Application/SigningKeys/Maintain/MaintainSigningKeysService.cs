// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Oidc;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.SigningKeys.Maintain;

/// <summary>
///     The Service that keeps the signing keys Authora manages on schedule. Every instance runs it every
///     <see cref="OidcOptions.KeyReloadInterval"/>; the lock of the key set makes sure only one changes the keys at a
///     time, so no leader instance is needed.
/// </summary>
/// <remarks>
///     A run creates the first key (active at once: no Client knows a key yet), creates a <em>next</em> key once the
///     rotation of the active key is due within <see cref="AutomaticKeysOptions.PublishLead"/>, records the promotion
///     once a next key activated (the old key retires), removes retired keys after
///     <see cref="AutomaticKeysOptions.RetainFor"/>, and replaces an active key this instance cannot decrypt.
/// </remarks>
/// <param name="repository">An Instance of a ISigningKeyRepository to load and save the keys.</param>
/// <param name="generator">Generates new keys.</param>
/// <param name="protector">Checks that the active key can be decrypted.</param>
/// <param name="auditLog">The audit log to record the changes.</param>
/// <param name="options">The settings of the keys.</param>
/// <param name="logger">The Logger to record the changes.</param>
public sealed class MaintainSigningKeysService(
    ISigningKeyRepository repository,
    SigningKeyGenerator generator,
    ISigningKeyProtector protector,
    IAuditLog auditLog,
    IOptions<OidcOptions> options,
    ILogger<MaintainSigningKeysService> logger)
{
    /// <summary>
    ///     How old an active key must be before an instance that cannot decrypt it replaces it. Keeps instances with
    ///     different Data Protection keys from replacing each other's keys on every run.
    /// </summary>
    public static readonly TimeSpan RecoveryDelay = TimeSpan.FromHours(1);

    /// <summary>
    ///     Brings the keys on schedule.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="waitForLock">
    ///     Whether to wait for another instance that holds the lock, as at startup, or to skip this run.
    /// </param>
    /// <param name="cancellationToken">CancellationToken to cancel the run.</param>
    /// <returns>
    ///     <see langword="true"/> if the run took place, <see langword="false"/> if it was skipped because another
    ///     instance holds the lock.
    /// </returns>
    public async Task<bool> ExecuteAsync(DateTime now, bool waitForLock, CancellationToken cancellationToken = default)
    {
        UtcGuard.EnsureUtc(now);

        await using var transaction = waitForLock
            ? await repository.BeginKeyChangeAsync(cancellationToken)
            : await repository.TryBeginKeyChangeAsync(cancellationToken);

        if (transaction is null)
        {
            return false;
        }

        var settings = options.Value.AutomaticKeys;
        var keys = (await repository.GetKeys(includeRemoved: false, cancellationToken)).ToList();
        var logs = new List<Action>();
        var changed = false;
        var activationRecorded = false;

        var active = SigningKeySchedule.GetActive(keys, now);

        if (active is null)
        {
            // The first key, or every key was removed: a next key that is already published goes first.
            active = SigningKeySchedule.GetNext(keys, now);

            if (active is null)
            {
                active = Create(keys, now, now, SigningKeyChangeReason.Scheduled, logs);
            }
            else
            {
                active.ActivateNow(now);
            }

            RecordActivated(active, SigningKeyChangeReason.Scheduled, logs);
            activationRecorded = true;
            changed = true;
        }

        // A next key activated since the last run: the keys before it retired at that moment.
        foreach (var earlier in keys.Where(key => key != active && key.HasActivated(now) && key.RetiresAt is null).ToList())
        {
            earlier.Retire(active.ActivatesAt);
            RecordRetired(earlier, SigningKeyChangeReason.Scheduled, settings, logs);

            if (!activationRecorded)
            {
                RecordActivated(active, SigningKeyChangeReason.Scheduled, logs);
                activationRecorded = true;
            }

            changed = true;
        }

        if (!CanDecrypt(active) && active.CreatedAt <= now - RecoveryDelay)
        {
            var unreadable = active;
            logs.Add(() => logger.SigningKeyReplacedAfterDecryptionFailure(unreadable.KeyId));

            active = Create(keys, now, now, SigningKeyChangeReason.Recovery, logs);
            unreadable.Retire(now);
            RecordRetired(unreadable, SigningKeyChangeReason.Recovery, settings, logs);
            RecordActivated(active, SigningKeyChangeReason.Recovery, logs);
            changed = true;
        }

        var rotationDue = SigningKeySchedule.GetRotationDue(active, settings);

        if (SigningKeySchedule.GetNext(keys, now) is null && rotationDue - now <= settings.PublishLead)
        {
            // Published for at least the lead, even if the rotation is overdue, e.g. after a long downtime.
            var activatesAt = rotationDue > now + settings.PublishLead ? rotationDue : now + settings.PublishLead;

            Create(keys, now, activatesAt, SigningKeyChangeReason.Scheduled, logs);
            changed = true;
        }

        foreach (var retired in keys.Where(key => key.IsPublished && key.RetiresAt + settings.RetainFor <= now).ToList())
        {
            retired.Remove(now);
            SigningKeyAudit.Record(auditLog, AuditEventTypes.SigningKeys.Removed, retired, SigningKeyChangeReason.Scheduled);
            logs.Add(() => logger.SigningKeyRemoved(retired.KeyId));
            changed = true;
        }

        if (changed)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        logs.ForEach(log => log());

        return true;
    }

    private ManagedSigningKey Create(List<ManagedSigningKey> keys, DateTime now, DateTime activatesAt, string reason, List<Action> logs)
    {
        var key = generator.Generate(options.Value.AutomaticKeys.KeySize, now, activatesAt);

        repository.AddKey(key);
        keys.Add(key);

        SigningKeyAudit.Record(auditLog, AuditEventTypes.SigningKeys.Created, key, reason, $"signs from {activatesAt:O}");
        logs.Add(() => logger.SigningKeyCreated(key.KeyId, activatesAt, reason));

        return key;
    }

    private void RecordActivated(ManagedSigningKey key, string reason, List<Action> logs)
    {
        SigningKeyAudit.Record(auditLog, AuditEventTypes.SigningKeys.Activated, key, reason);
        logs.Add(() => logger.SigningKeyActivated(key.KeyId, reason));
    }

    private void RecordRetired(ManagedSigningKey key, string reason, AutomaticKeysOptions settings, List<Action> logs)
    {
        var removesAt = key.RetiresAt!.Value + settings.RetainFor;

        SigningKeyAudit.Record(auditLog, AuditEventTypes.SigningKeys.Retired, key, reason, $"published until {removesAt:O}");
        logs.Add(() => logger.SigningKeyRetired(key.KeyId, removesAt, reason));
    }

    private bool CanDecrypt(ManagedSigningKey key)
    {
        if (key.ProtectedPrivateKey is null)
        {
            return false;
        }

        var privateKey = protector.Unprotect(key.ProtectedPrivateKey);

        if (privateKey is null)
        {
            return false;
        }

        CryptographicOperations.ZeroMemory(privateKey);

        return true;
    }
}
