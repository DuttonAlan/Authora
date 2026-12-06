// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Oidc;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.SigningKeys.Get;

/// <summary>
///     The Service to get the signing keys, in both modes of key management.
/// </summary>
/// <param name="repository">An Instance of a ISigningKeyRepository to load the keys Authora manages.</param>
/// <param name="provider">The keys in use, for the key files.</param>
/// <param name="options">The settings of the keys.</param>
/// <param name="timeProvider">The clock.</param>
public sealed class GetSigningKeysService(
    ISigningKeyRepository repository,
    ISigningKeyProvider provider,
    IOptions<OidcOptions> options,
    TimeProvider timeProvider)
{
    /// <summary>
    ///     Gets the keys. Never returns a private key.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The keys Authora manages, newest first, including removed ones, then the key files.</returns>
    public async Task<SigningKeysResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var responses = new List<SigningKeyResponse>();

        if (settings.KeyManagement == KeyManagementMode.Automatic)
        {
            var keys = await repository.GetKeys(includeRemoved: true, cancellationToken);
            var now = timeProvider.GetUtcNow().UtcDateTime;

            responses.AddRange(keys
                .OrderByDescending(key => key.ActivatesAt)
                .ThenByDescending(key => key.CreatedAt)
                .Select(key => ToResponse(key, keys, settings.AutomaticKeys, now)));
        }

        var signingKey = settings.KeyManagement == KeyManagementMode.Files ? TryGetSigningKeyId() : null;

        // Key files: in Files mode all keys, in Automatic mode those of AdditionalKeyPaths.
        responses.AddRange(provider.PublishedKeys
            .Where(key => responses.All(response => response.KeyId != key.KeyId))
            .Select(key => new SigningKeyResponse(
                null,
                key.KeyId,
                SigningKey.Algorithm,
                key.KeyId == signingKey ? SigningKeyState.Active : SigningKeyState.Published,
                SigningKeySource.File,
                null,
                null,
                null,
                null,
                null,
                null)));

        return new SigningKeysResponse(settings.KeyManagement, responses);
    }

    /// <summary>
    ///     Describes a key Authora manages.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="keys">All keys, for the active and the next one.</param>
    /// <param name="settings">The settings of the schedule.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns>The description.</returns>
    internal static SigningKeyResponse ToResponse(
        ManagedSigningKey key,
        IReadOnlyList<ManagedSigningKey> keys,
        AutomaticKeysOptions settings,
        DateTime now)
    {
        var active = SigningKeySchedule.GetActive(keys, now);
        var state = SigningKeySchedule.GetState(key, active, now);

        var retiresAt = key.RetiresAt ?? state switch
        {
            SigningKeyState.Active => SigningKeySchedule.GetNext(keys, now)?.ActivatesAt ?? SigningKeySchedule.GetRotationDue(key, settings),

            // A newer key activated, but the maintenance has not recorded it yet.
            SigningKeyState.Retired => active?.ActivatesAt,
            _ => null
        };

        return new SigningKeyResponse(
            key.Id,
            key.KeyId,
            key.Algorithm,
            state,
            SigningKeySource.Automatic,
            key.CreatedAt,
            key.ActivatesAt,
            retiresAt,
            state == SigningKeyState.Retired ? retiresAt + settings.RetainFor : null,
            key.RemovedAt,
            key.RevokedAt);
    }

    private string? TryGetSigningKeyId()
    {
        try
        {
            return provider.SigningKey.KeyId;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
