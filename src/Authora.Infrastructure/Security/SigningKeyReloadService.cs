// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Oidc;
using Authora.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Infrastructure.Security;

/// <summary>
///     Reloads the signing keys every <see cref="OidcOptions.KeyReloadInterval"/>, so keys can be rotated without a
///     restart, and records every change of the keys in the audit log.
/// </summary>
/// <remarks>
///     The keys are compared with the last <see cref="AuditEventTypes.System.SigningKeysChanged"/> event at startup
///     too, so a rotation by restart is recorded as well. The check and the record run under the advisory lock
///     <see cref="AdvisoryLockKeys.SigningKeys"/>, so several instances that load the same keys record the change only
///     once, even if they check at the same moment. While instances load different keys, e.g. during a rollout of
///     new key files, each records its keys when it starts or reloads them.
/// </remarks>
/// <param name="provider">The provider of the keys.</param>
/// <param name="scopeFactory">Creates a scope with its own DbContext for the audit log.</param>
/// <param name="options">The reload interval.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="logger">The Logger to record failed reloads.</param>
public sealed class SigningKeyReloadService(
    PemSigningKeyProvider provider,
    IServiceScopeFactory scopeFactory,
    IOptions<OidcOptions> options,
    TimeProvider timeProvider,
    ILogger<SigningKeyReloadService> logger) : BackgroundService
{
    private string? _recordedKeys;

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RecordIfChangedAsync(stoppingToken);

        using var timer = new PeriodicTimer(options.Value.KeyReloadInterval, timeProvider);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                provider.Reload();
            }
            catch (Exception exception) when (exception is InvalidOperationException or OptionsValidationException)
            {
                logger.SigningKeysReloadFailed(exception);
            }

            await RecordIfChangedAsync(stoppingToken);
        }
    }

    /// <summary>
    ///     Records the current keys in the audit log unless they are the latest recorded ones.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the check.</param>
    /// <returns>A Task that completes once the keys are checked and, if needed, recorded.</returns>
    internal async Task RecordIfChangedAsync(CancellationToken cancellationToken)
    {
        var signingKeyId = provider.SigningKey.KeyId;
        var details = $"Published: {string.Join(", ", provider.PublishedKeys.Select(key => key.KeyId))}";
        var keys = $"{signingKeyId} {details}";

        if (keys == _recordedKeys)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
            var auditEventRepository = scope.ServiceProvider.GetRequiredService<IAuditEventRepository>();

            // Check and record under a lock, so instances that start or reload at the same moment do not both see the
            // old keys as the latest record and record the same change twice.
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({AdvisoryLockKeys.SigningKeys})", cancellationToken);

            var latest = await auditEventRepository.GetLatest(AuditEventTypes.System.SigningKeysChanged, cancellationToken);

            if (latest?.TargetId != signingKeyId || latest.Details != details)
            {
                scope.ServiceProvider.GetRequiredService<IAuditLog>().Record(
                    new AuditEntry(AuditEventTypes.System.SigningKeysChanged, AuditTargetTypes.SigningKey, signingKeyId, details));
                await context.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            _recordedKeys = keys;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // E.g. the database is unavailable. The keys are in use anyway, only the record is missing for now.
            logger.SigningKeysAuditFailed(exception);
        }
    }
}
