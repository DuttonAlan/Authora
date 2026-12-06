// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.SigningKeys.Get;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.SigningKeys.Rotate;

/// <summary>
///     The Service to start a rotation of the signing keys before it is due.
/// </summary>
/// <param name="repository">An Instance of a ISigningKeyRepository to load and save the keys.</param>
/// <param name="generator">Generates the new key.</param>
/// <param name="reloader">Loads the new key into this instance right away.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="options">The settings of the keys.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class RotateSigningKeyService(
    ISigningKeyRepository repository,
    SigningKeyGenerator generator,
    ISigningKeyReloader reloader,
    IAuditLog auditLog,
    IOptions<OidcOptions> options,
    TimeProvider timeProvider,
    ILogger<RotateSigningKeyService> logger)
{
    /// <summary>
    ///     Creates a next key that is published now and signs after <see cref="AutomaticKeysOptions.PublishLead"/>.
    ///     The active key retires then.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The new key.</returns>
    /// <exception cref="ConflictException">
    ///     Thrown when the keys are key files, or a next key is already waiting.
    /// </exception>
    public async Task<SigningKeyResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;

        if (settings.KeyManagement != KeyManagementMode.Automatic)
        {
            throw new ConflictException(
                "The signing keys are key files. Rotate them by replacing the files, or set 'Authora:Oidc:KeyManagement' to Automatic.");
        }

        await using var transaction = await repository.BeginKeyChangeAsync(cancellationToken);

        var keys = (await repository.GetKeys(includeRemoved: false, cancellationToken)).ToList();
        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (SigningKeySchedule.GetNext(keys, now) is { } waiting)
        {
            throw new ConflictException(
                $"Key {waiting.KeyId} is already waiting to sign from {waiting.ActivatesAt:O}. Revoke it first to start over.");
        }

        var activatesAt = now + settings.AutomaticKeys.PublishLead;
        var key = generator.Generate(settings.AutomaticKeys.KeySize, now, activatesAt);

        repository.AddKey(key);
        keys.Add(key);
        SigningKeyAudit.Record(auditLog, AuditEventTypes.SigningKeys.Created, key, SigningKeyChangeReason.Manual, $"signs from {activatesAt:O}");

        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.SigningKeyCreated(key.KeyId, activatesAt, SigningKeyChangeReason.Manual);

        await reloader.ReloadAsync(cancellationToken);

        return GetSigningKeysService.ToResponse(key, keys, settings.AutomaticKeys, now);
    }
}
