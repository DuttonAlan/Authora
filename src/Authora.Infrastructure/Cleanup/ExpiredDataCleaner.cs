// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Telemetry;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Infrastructure.Cleanup;

/// <summary>
///     Deletes Authorization Codes, Grants, Access and Refresh Tokens, Sessions, email tokens and webhook deliveries that were
///     delivered, given up or revoked more than <see cref="CleanupOptions.Retention"/> ago, pending sign-ins, passkey challenges and the records of used DPoP proofs as soon as they expired, pushed authorization requests as soon as they expired or were used, and audit events older
///     than <see cref="CleanupOptions.AuditRetention"/> with their links of the hash chain, as well as signing keys removed from the JWKS more than that ago.
/// </summary>
/// <remarks>
///     Grants approved in a Session that is not revoked are kept until it is, even without tokens, so the Clients that
///     received tokens in the Session are still notified when it ends (back-channel logout).
///     Rows are deleted in batches of <see cref="CleanupOptions.BatchSize"/>, each in its own statement, so a large
///     backlog does not lock a table for long. The audit events are deleted in one transaction under the lock of
///     <see cref="Auditing.AuditChainSealer"/>. A run holds the advisory lock <see cref="AdvisoryLockKeys.Cleanup"/>,
///     so of several instances that start a run at the same time only one cleans up; the others skip their run.
/// </remarks>
/// <param name="context">The DbContext to delete from.</param>
/// <param name="options">The retention and batch size.</param>
/// <param name="auditLog">The audit log to record where the hash chain starts after deleting its start.</param>
/// <param name="logger">The Logger to record how many rows were deleted.</param>
public sealed class ExpiredDataCleaner(
    AuthoraContext context,
    IOptions<CleanupOptions> options,
    IAuditLog auditLog,
    ILogger<ExpiredDataCleaner> logger)
{
    /// <summary>
    ///     Deletes everything that expired or was revoked before <paramref name="now"/> minus the retention, unless
    ///     another instance is cleaning up at the moment.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="cancellationToken">CancellationToken to cancel the cleanup.</param>
    /// <returns>
    ///     A Task that completes once all batches are deleted, with <see langword="true"/>, or at once with
    ///     <see langword="false"/> if another instance holds the lock of the cleanup and this run was skipped.
    /// </returns>
    public async Task<bool> CleanAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        using var activity = AuthoraTelemetry.StartActivity(AuthoraTelemetry.Spans.ExpiredDataCleanup);

        var cleaned = await TryCleanAsync(now, cancellationToken);

        activity.SetResult(cleaned ? "cleaned" : "skipped");

        return cleaned;
    }

    private async Task<bool> TryCleanAsync(DateTime now, CancellationToken cancellationToken)
    {
        // A session-level lock on a connection kept open for the run: the batches run in statements and transactions
        // of their own, so a transaction-level lock could not span them. If the instance dies, PostgreSQL releases the
        // lock with the connection.
        await context.Database.OpenConnectionAsync(cancellationToken);

        try
        {
            var acquired = await context.Database
                .SqlQuery<bool>($"SELECT pg_try_advisory_lock({AdvisoryLockKeys.Cleanup}) AS \"Value\"")
                .SingleAsync(cancellationToken);

            if (!acquired)
            {
                logger.CleanupSkipped();

                return false;
            }

            try
            {
                await CleanUnderLockAsync(now, cancellationToken);
            }
            finally
            {
                // Without the token: a cancelled run must still release the lock before the connection goes back to
                // the pool.
                await context.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_unlock({AdvisoryLockKeys.Cleanup})",
                    CancellationToken.None);
            }

            return true;
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private async Task CleanUnderLockAsync(DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now - options.Value.Retention;

        // Consumed codes and Refresh Tokens are kept until the cutoff too, so reuse detection still works meanwhile.
        var authorizationCodes = await DeleteInBatchesAsync(
            context.AuthorizationCodes.Where(code => code.ExpiresAt < cutoff).Select(code => code.Id),
            ids => context.AuthorizationCodes.Where(code => ids.Contains(code.Id)),
            cancellationToken);

        var accessTokens = await DeleteInBatchesAsync(
            context.AccessTokens.Where(token => token.ExpiresAt < cutoff).Select(token => token.Id),
            ids => context.AccessTokens.Where(token => ids.Contains(token.Id)),
            cancellationToken);

        var refreshTokens = await DeleteInBatchesAsync(
            context.RefreshTokens.Where(token => token.ExpiresAt < cutoff).Select(token => token.Id),
            ids => context.RefreshTokens.Where(token => ids.Contains(token.Id)),
            cancellationToken);

        // The remaining tokens of a revoked Grant are invalid anyway. They are deleted here in batches, because the
        // cascade below would delete all tokens of a Grant in one statement, and a long-running Grant can have many.
        var revokedGrantIds = context.Grants.Where(grant => grant.RevokedAt < cutoff).Select(grant => grant.Id);

        accessTokens += await DeleteInBatchesAsync(
            context.AccessTokens.Where(token => revokedGrantIds.Contains(token.GrantId)).Select(token => token.Id),
            ids => context.AccessTokens.Where(token => ids.Contains(token.Id)),
            cancellationToken);

        refreshTokens += await DeleteInBatchesAsync(
            context.RefreshTokens.Where(token => revokedGrantIds.Contains(token.GrantId)).Select(token => token.Id),
            ids => context.RefreshTokens.Where(token => ids.Contains(token.Id)),
            cancellationToken);

        // After the tokens: a Grant without tokens can no longer be used, and a revoked Grant has none left. A Grant
        // approved in a Session that has not been revoked is kept nonetheless: it is the only record that its Client
        // received tokens in the Session, and the Client must get a back-channel logout notification when the Session
        // is revoked. It goes once the Session is revoked or deleted below, at most the Session lifetime later.
        var grants = await DeleteInBatchesAsync(
            context.Grants
                .Where(grant => grant.RevokedAt < cutoff
                    || (grant.CreatedAt < cutoff
                        && !context.AccessTokens.Any(token => token.GrantId == grant.Id)
                        && !context.RefreshTokens.Any(token => token.GrantId == grant.Id)))
                .Where(grant => grant.SessionId == null
                    || !context.Sessions.Any(session => session.Id == grant.SessionId && session.RevokedAt == null))
                .Select(grant => grant.Id),
            ids => context.Grants.Where(grant => ids.Contains(grant.Id)),
            cancellationToken);

        var sessions = await DeleteInBatchesAsync(
            context.Sessions.Where(session => session.ExpiresAt < cutoff || session.RevokedAt < cutoff).Select(session => session.Id),
            ids => context.Sessions.Where(session => ids.Contains(session.Id)),
            cancellationToken);

        // Used tokens are kept until the cutoff like the others; they cannot be used again anyway.
        var linkTokens = await DeleteExpiredLinkTokensAsync(cutoff, cancellationToken);

        logger.ExpiredDataDeleted(authorizationCodes, accessTokens, refreshTokens, grants, sessions, linkTokens, cutoff);

        // Without the retention: an expired or completed pending sign-in can never be used again, and the audit log
        // records how it ended.
        var pendingSignIns = await DeleteInBatchesAsync(
            context.SignInChallenges.Where(challenge => challenge.ExpiresAt < now).Select(challenge => challenge.Id),
            ids => context.SignInChallenges.Where(challenge => ids.Contains(challenge.Id)),
            cancellationToken);

        logger.PendingSignInsDeleted(pendingSignIns, now);

        // Kept for an hour, because the number of codes per hour is counted from them.
        var codeCutoff = now - TimeSpan.FromHours(1);
        var emailSignInCodes = await DeleteInBatchesAsync(
            context.EmailSignInCodes.Where(code => code.ExpiresAt < codeCutoff).Select(code => code.Id),
            ids => context.EmailSignInCodes.Where(code => ids.Contains(code.Id)),
            cancellationToken);

        logger.EmailSignInCodesDeleted(emailSignInCodes, codeCutoff);

        // Without the retention as well: an expired registration can never be confirmed, and it holds the address and
        // Name of someone who may not have an account.
        var registrations = await DeleteInBatchesAsync(
            context.PendingRegistrations.Where(request => request.ExpiresAt < now).Select(request => request.Id),
            ids => context.PendingRegistrations.Where(request => ids.Contains(request.Id)),
            cancellationToken);

        // Kept for an hour, because the number of registration emails per hour is counted from them.
        var registrationEmails = await DeleteInBatchesAsync(
            context.RegistrationEmails.Where(email => email.SentAt < codeCutoff).Select(email => email.Id),
            ids => context.RegistrationEmails.Where(email => ids.Contains(email.Id)),
            cancellationToken);

        logger.RegistrationsDeleted(registrations, registrationEmails, now);

        // Without the retention as well: a forgotten browser is treated like an unknown one.
        var knownDevices = await DeleteInBatchesAsync(
            context.KnownDevices.Where(device => device.ExpiresAt < now).Select(device => device.Id),
            ids => context.KnownDevices.Where(device => ids.Contains(device.Id)),
            cancellationToken);

        logger.KnownDevicesDeleted(knownDevices, now);

        // Without the retention as well: a challenge of a passkey ceremony is short-lived and used at most once.
        var passkeyChallenges = await DeleteInBatchesAsync(
            context.PasskeyChallenges.Where(challenge => challenge.ExpiresAt < now).Select(challenge => challenge.Id),
            ids => context.PasskeyChallenges.Where(challenge => ids.Contains(challenge.Id)),
            cancellationToken);

        logger.PasskeyChallengesDeleted(passkeyChallenges, now);

        // Without the retention as well: an expired or consumed pushed authorization request can never be used again.
        var pushedRequests = await DeleteInBatchesAsync(
            context.PushedAuthorizationRequests
                .Where(request => request.ExpiresAt < now || request.ConsumedAt != null)
                .Select(request => request.Id),
            ids => context.PushedAuthorizationRequests.Where(request => ids.Contains(request.Id)),
            cancellationToken);

        logger.PushedAuthorizationRequestsDeleted(pushedRequests, now);

        // Without the retention as well: a DPoP proof that expired is rejected for its age, so its record is not needed.
        var dpopProofs = await DeleteInBatchesAsync(
            context.UsedDpopProofs.Where(proof => proof.ExpiresAt < now).Select(proof => proof.Id),
            ids => context.UsedDpopProofs.Where(proof => ids.Contains(proof.Id)),
            cancellationToken);

        logger.DpopProofsDeleted(dpopProofs, now);

        // Delivered and given up webhook deliveries are kept for the delivery history, for the audit retention. Pending ones are
        // never deleted here.
        var auditCutoff = now - options.Value.AuditRetention;
        var webhookDeliveries = await DeleteInBatchesAsync(
            context.WebhookDeliveries
                .Where(delivery => (delivery.DeliveredAt != null && delivery.DeliveredAt < auditCutoff)
                    || (delivery.GivenUpAt != null && delivery.GivenUpAt < auditCutoff))
                .Select(delivery => delivery.Id),
            ids => context.WebhookDeliveries.Where(delivery => ids.Contains(delivery.Id)),
            cancellationToken);

        logger.WebhookDeliveriesDeleted(webhookDeliveries, auditCutoff);

        var auditEvents = await DeleteAuditEventsAsync(auditCutoff, cancellationToken);

        logger.AuditEventsDeleted(auditEvents, auditCutoff);

        // Removed signing keys are kept (public part only) as long as the audit events that name them.
        var signingKeys = await DeleteInBatchesAsync(
            context.SigningKeys.Where(key => key.RemovedAt < auditCutoff).Select(key => key.Id),
            ids => context.SigningKeys.Where(key => ids.Contains(key.Id)),
            cancellationToken);

        logger.SigningKeysDeleted(signingKeys, auditCutoff);
    }

    /// <summary>
    ///     Deletes the audit events that occurred before the cutoff, and their links of the hash chain.
    /// </summary>
    /// <remarks>
    ///     The chain is only cut from its start, up to the first link with an event that is kept, so the remaining
    ///     links still verify. An expired event sealed after a newer one is therefore kept until that one expires.
    ///     The last link is always kept, so the chain continues instead of starting again.
    /// </remarks>
    private async Task<int> DeleteAuditEventsAsync(DateTime cutoff, CancellationToken cancellationToken)
    {
        // Under the lock of the sealing, so it cannot link an event that is deleted here, or add links while the
        // first kept link is determined. Sealing waits meanwhile.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({AdvisoryLockKeys.AuditChain})", cancellationToken);

        // Events that were never sealed, e.g. older than the first sealing looked back. Deleted before the cut is
        // recorded below, so that record is never one of them.
        var auditEvents = await DeleteInBatchesAsync(
            context.AuditEvents
                .Where(auditEvent => auditEvent.OccurredAt < cutoff)
                .Where(auditEvent => !context.AuditChainLinks.Any(link => link.EventId == auditEvent.Id))
                .Select(auditEvent => auditEvent.Id),
            ids => context.AuditEvents.Where(auditEvent => ids.Contains(auditEvent.Id)),
            cancellationToken);

        var firstKept = await context.AuditChainLinks
            .Where(link => context.AuditEvents.Any(auditEvent => auditEvent.Id == link.EventId && auditEvent.OccurredAt >= cutoff))
            .OrderBy(link => link.Sequence)
            .Select(link => (long?)link.Sequence)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await context.AuditChainLinks.MaxAsync(link => (long?)link.Sequence, cancellationToken)
            ?? 0;

        var expiredLinks = context.AuditChainLinks.Where(link => link.Sequence < firstKept);

        // Recorded before deleting and sealed into the chain like every event, so the verification can tell this cut
        // from links deleted directly in the database. Recorded again if a cleanup stopped halfway.
        if (await expiredLinks.AnyAsync(cancellationToken))
        {
            await auditLog.RecordNowAsync(
                new AuditEntry(
                    AuditEventTypes.System.AuditChainTruncated,
                    AuditTargetTypes.AuditChainLink,
                    firstKept.ToString(CultureInfo.InvariantCulture),
                    $"Links before Sequence {firstKept} with events before {cutoff:O} deleted after the retention"),
                cancellationToken);

            logger.AuditChainTruncated(firstKept, cutoff);
        }

        // The events first: a link without its event would be reported as a deleted event if the cleanup stops here.
        auditEvents += await DeleteInBatchesAsync(
            context.AuditEvents
                .Where(auditEvent => expiredLinks.Any(link => link.EventId == auditEvent.Id))
                .Select(auditEvent => auditEvent.Id),
            ids => context.AuditEvents.Where(auditEvent => ids.Contains(auditEvent.Id)),
            cancellationToken);

        await DeleteInBatchesAsync(
            expiredLinks.Select(link => link.Sequence),
            sequences => context.AuditChainLinks.Where(link => sequences.Contains(link.Sequence)),
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return auditEvents;
    }

    /// <summary>
    ///     Deletes the one-time tokens of email links that expired before the cutoff, in batches like
    ///     <see cref="DeleteInBatchesAsync{TEntity}"/>.
    /// </summary>
    /// <remarks>
    ///     SQL instead of <c>DeleteInBatchesAsync&lt;EmailToken&gt;</c>, whose count would reach the log through a
    ///     call that static analysis (CodeQL) reads as returning an email address because of the type name. The table
    ///     and columns come from <see cref="EmailTokenConfiguration"/>; the values are parameters.
    /// </remarks>
    private async Task<int> DeleteExpiredLinkTokensAsync(DateTime cutoff, CancellationToken cancellationToken)
    {
        var batchSize = options.Value.BatchSize;
        var total = 0;
        int deleted;

        do
        {
            deleted = await context.Database.ExecuteSqlRawAsync(
                EmailTokenConfiguration.DeleteExpiredBatchSql,
                [cutoff, batchSize],
                cancellationToken);
            total += deleted;
        }
        while (deleted == batchSize);

        return total;
    }

    private Task<int> DeleteInBatchesAsync<TEntity>(
        IQueryable<Guid> expiredIds,
        Func<IQueryable<Guid>, IQueryable<TEntity>> rowsWithIds,
        CancellationToken cancellationToken)
    {
        return DeleteInBatchesAsync<TEntity, Guid>(expiredIds, rowsWithIds, cancellationToken);
    }

    private async Task<int> DeleteInBatchesAsync<TEntity, TKey>(
        IQueryable<TKey> expiredIds,
        Func<IQueryable<TKey>, IQueryable<TEntity>> rowsWithIds,
        CancellationToken cancellationToken)
    {
        var batchSize = options.Value.BatchSize;
        var total = 0;
        int deleted;

        do
        {
            // DELETE ... WHERE "Id" IN (SELECT "Id" ... LIMIT @batchSize)
            deleted = await rowsWithIds(expiredIds.Take(batchSize)).ExecuteDeleteAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == batchSize);

        return total;
    }
}
