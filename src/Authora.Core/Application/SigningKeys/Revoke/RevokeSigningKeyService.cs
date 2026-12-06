// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Oidc;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.SigningKeys.Revoke;

/// <summary>
///     The Service to revoke a signing key in an emergency, e.g. after its private key leaked.
/// </summary>
/// <param name="repository">An Instance of a ISigningKeyRepository to load and save the keys.</param>
/// <param name="generator">Generates a new active key if needed.</param>
/// <param name="reloader">Loads the changed keys into this instance right away.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="options">The settings of the keys.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class RevokeSigningKeyService(
    ISigningKeyRepository repository,
    SigningKeyGenerator generator,
    ISigningKeyReloader reloader,
    IAuditLog auditLog,
    IOptions<OidcOptions> options,
    TimeProvider timeProvider,
    ILogger<RevokeSigningKeyService> logger)
{
    /// <summary>
    ///     Removes a key from the JWKS at once and deletes its private key. If it is the active key, the next key signs
    ///     from now on, or a new key if there is none, without a lead time: tokens signed with the revoked key stop
    ///     validating, and Clients that cached the JWKS reject the new tokens until they fetch it again.
    /// </summary>
    /// <param name="id">Id of the key.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the key is revoked.</returns>
    /// <exception cref="NotFoundException">Thrown when the key does not exist.</exception>
    /// <exception cref="ConflictException">Thrown when the keys are key files, or the key is already removed.</exception>
    public async Task ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;

        if (settings.KeyManagement != KeyManagementMode.Automatic)
        {
            throw new ConflictException("The signing keys are key files. Remove a key by removing its file from the configuration.");
        }

        await using var transaction = await repository.BeginKeyChangeAsync(cancellationToken);

        var keys = (await repository.GetKeys(includeRemoved: true, cancellationToken)).ToList();
        var key = keys.FirstOrDefault(candidate => candidate.Id == id)
            ?? throw new NotFoundException($"Signing key '{id}' was not found.");

        if (!key.IsPublished)
        {
            throw new ConflictException($"The key {key.KeyId} is no longer published.");
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var state = SigningKeySchedule.GetState(key, SigningKeySchedule.GetActive(keys, now), now);
        string? replacementKeyId = null;

        key.Revoke(now);
        SigningKeyAudit.Record(auditLog, AuditEventTypes.SigningKeys.Revoked, key, SigningKeyChangeReason.Revoked, $"was {state}");

        if (state == SigningKeyState.Active)
        {
            var replacement = SigningKeySchedule.GetNext(keys, now);

            if (replacement is null)
            {
                replacement = generator.Generate(settings.AutomaticKeys.KeySize, now, now);
                repository.AddKey(replacement);
                SigningKeyAudit.Record(auditLog, AuditEventTypes.SigningKeys.Created, replacement, SigningKeyChangeReason.Revoked, $"signs from {now:O}");
            }
            else
            {
                replacement.ActivateNow(now);
            }

            SigningKeyAudit.Record(auditLog, AuditEventTypes.SigningKeys.Activated, replacement, SigningKeyChangeReason.Revoked);
            replacementKeyId = replacement.KeyId;
        }

        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.SigningKeyRevoked(key.KeyId, state);

        if (replacementKeyId is not null)
        {
            logger.SigningKeyActivated(replacementKeyId, SigningKeyChangeReason.Revoked);
        }

        await reloader.ReloadAsync(cancellationToken);
    }
}
