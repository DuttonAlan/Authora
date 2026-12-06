// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;

using Authora.Core.Abstractions;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.SigningKeys;
using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Infrastructure.Security;

/// <summary>
///     Provides the signing keys Authora manages itself (<see cref="KeyManagementMode.Automatic"/>): reads them from
///     the database, decrypts the private part of the active key, and adds the key files of
///     <see cref="OidcOptions.AdditionalKeyPaths"/> to the published keys.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="AutomaticSigningKeyService"/> loads the keys at startup and every
///         <see cref="OidcOptions.KeyReloadInterval"/>, so a promotion reaches every instance within one interval. The
///         key that signs is the one the schedule makes active at the time of the load (see
///         <see cref="SigningKeySchedule.GetActive"/>), so all instances switch at about the same time. Because a next
///         key is published long before it signs, an instance that still signs with the previous key for a moment is
///         harmless.
///     </para>
///     <para>
///         A failed load keeps the previous keys. Keys that are no longer published are only disposed with the
///         provider, because a request may still be signing with them.
///     </para>
/// </remarks>
/// <param name="scopeFactory">Creates a scope with its own DbContext for each load.</param>
/// <param name="protector">Decrypts the private keys.</param>
/// <param name="options">The settings with the key files.</param>
/// <param name="environment">The host environment, whose content root relative paths are resolved against.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="logger">The Logger to record the loaded keys and failures.</param>
public sealed class DatabaseSigningKeyProvider(
    IServiceScopeFactory scopeFactory,
    ISigningKeyProtector protector,
    IOptionsMonitor<OidcOptions> options,
    IHostEnvironment environment,
    TimeProvider timeProvider,
    ILogger<DatabaseSigningKeyProvider> logger) : ISigningKeyProvider, ISigningKeyReloader, IDisposable
{
    private readonly SemaphoreSlim _reloadLock = new(1, 1);

    // Keys loaded from the database by Id, public only or with the private part, so a load decrypts and parses only
    // new keys.
    private readonly Dictionary<(Guid Id, bool WithPrivateKey), SigningKey> _loaded = [];

    // Keys that are no longer published, disposed with the provider.
    private readonly List<SigningKey> _discarded = [];

    // Keys whose private part could not be decrypted, so the failure is logged once per key.
    private readonly HashSet<Guid> _reportedFailures = [];

    private IReadOnlyList<SigningKey> _fileKeys = [];
    private string? _fileFingerprint;

    // The reason the last load of the key files failed, or null; reported as the LoadFailure of the snapshot.
    private string? _fileLoadFailure;

    private volatile SigningKeySnapshot _current = SigningKeySnapshot.Empty;

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no key can sign: the keys are not loaded yet, or the active key cannot be decrypted.
    /// </exception>
    public SigningKey SigningKey => _current.SigningKey
        ?? throw new InvalidOperationException(_current.ActiveKeyId is null
            ? "No signing key is loaded yet."
            : $"The active signing key {_current.ActiveKeyId} cannot be decrypted with the Data Protection keys of this instance.");

    /// <inheritdoc/>
    public IReadOnlyList<SigningKey> PublishedKeys => _current.PublishedKeys;

    /// <summary>
    ///     The state of the last load, for the health check.
    /// </summary>
    public SigningKeySnapshot Current => _current;

    /// <summary>
    ///     The reason the last maintenance failed, or <see langword="null"/> if it succeeded. Set by
    ///     <see cref="AutomaticSigningKeyService"/> and reported by the health check.
    /// </summary>
    public string? MaintenanceFailure { get; internal set; }

    /// <inheritdoc/>
    /// <remarks>
    ///     The active key is chosen for the current time, read once the load holds the reload lock: a time read
    ///     earlier could predate a revocation the load already sees, and then neither the revoked key nor its
    ///     replacement, which activates at the time of the revocation, would sign.
    /// </remarks>
    public Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        return ReloadCoreAsync(null, cancellationToken);
    }

    /// <summary>
    ///     Loads the keys from the database and the key files, and uses the key the schedule makes active at
    ///     <paramref name="now"/>. For tests that simulate a point in time; a live load uses
    ///     <see cref="ReloadAsync(CancellationToken)"/>.
    /// </summary>
    /// <param name="now">The point in time (UTC) the active key is chosen for.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the load.</param>
    /// <returns>A Task that completes once the keys are in use.</returns>
    public Task ReloadAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        return ReloadCoreAsync(now, cancellationToken);
    }

    /// <summary>
    ///     Disposes all keys, including discarded ones.
    /// </summary>
    public void Dispose()
    {
        foreach (var key in _loaded.Values.Concat(_discarded).Concat(_fileKeys))
        {
            key.Dispose();
        }

        _loaded.Clear();
        _discarded.Clear();
        _reloadLock.Dispose();
    }

    private async Task ReloadCoreAsync(DateTime? at, CancellationToken cancellationToken)
    {
        await _reloadLock.WaitAsync(cancellationToken);

        try
        {
            var now = at ?? timeProvider.GetUtcNow().UtcDateTime;
            List<ManagedSigningKey> keys;

            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

                keys = await context.SigningKeys
                    .AsNoTracking()
                    .Where(key => key.RemovedAt == null)
                    .ToListAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _current = _current with { LoadFailure = exception.Message };
                throw;
            }

            var fileKeys = LoadFileKeys();
            var active = SigningKeySchedule.GetActive(keys, now);
            var signingKey = active is null ? null : TryGetKey(active, withPrivateKey: true);

            // The active key first, then the next one, then the retired ones, newest first; then the key files.
            var published = keys
                .OrderByDescending(key => key == active)
                .ThenByDescending(key => key.ActivatesAt)
                .Select(key => key == active && signingKey is not null ? signingKey : TryGetKey(key, withPrivateKey: false))
                .OfType<SigningKey>()
                .Concat(fileKeys)
                .ToList();

            var previous = _current;

            _current = new SigningKeySnapshot(
                signingKey,
                published,
                active?.KeyId,
                active is not null && signingKey is null,
                active is null ? null : active.ActivatesAt,
                SigningKeySchedule.GetNext(keys, now) is not null,
                _fileLoadFailure,
                now);

            DiscardUnpublished(keys);

            if (signingKey is not null && (previous.SigningKey?.KeyId != signingKey.KeyId || previous.PublishedKeys.Count != published.Count))
            {
                logger.AutomaticSigningKeysLoaded(signingKey.KeyId, published.Count);
            }
        }
        finally
        {
            _reloadLock.Release();
        }
    }

    // Returns the cached key, or loads it into the cache, which owns it from then on.
    private SigningKey? TryGetKey(ManagedSigningKey key, bool withPrivateKey)
    {
        var cacheKey = (key.Id, withPrivateKey);

        if (!_loaded.ContainsKey(cacheKey))
        {
            if (withPrivateKey)
            {
                TryDecrypt(key, cacheKey);
            }
            else
            {
                _loaded[cacheKey] = ParsePublicKey(key);
            }
        }

        return _loaded.TryGetValue(cacheKey, out var loaded) ? loaded : null;
    }

    private void TryDecrypt(ManagedSigningKey key, (Guid, bool) cacheKey)
    {
        var privateKey = key.ProtectedPrivateKey is null ? null : protector.Unprotect(key.ProtectedPrivateKey);

        if (privateKey is not null)
        {
            RSA? rsa = RSA.Create();

            try
            {
                rsa.ImportPkcs8PrivateKey(privateKey, out _);
                var signingKey = new SigningKey(rsa);
                rsa = null;

                // The private key must belong to the published public key.
                if (signingKey.KeyId == key.KeyId)
                {
                    _loaded[cacheKey] = signingKey;
                    _reportedFailures.Remove(key.Id);
                    return;
                }

                signingKey.Dispose();
            }
            catch (Exception exception) when (exception is CryptographicException or ArgumentException)
            {
                // Reported below like a key that cannot be decrypted.
            }
            finally
            {
                rsa?.Dispose();
                CryptographicOperations.ZeroMemory(privateKey);
            }
        }

        if (_reportedFailures.Add(key.Id))
        {
            logger.SigningKeyDecryptionFailed(key.KeyId);
        }
    }

    private static SigningKey ParsePublicKey(ManagedSigningKey key)
    {
        RSA? rsa = RSA.Create();

        try
        {
            rsa.ImportSubjectPublicKeyInfo(key.PublicKey, out _);
            var signingKey = new SigningKey(rsa);
            rsa = null;

            return signingKey;
        }
        finally
        {
            rsa?.Dispose();
        }
    }

    // Reads the key files again, and parses them only if a file or a path changed. A failure keeps the previous keys
    // and is reported by the health check until a load of the files succeeds.
    private IReadOnlyList<SigningKey> LoadFileKeys()
    {
        try
        {
            var files = SigningKeySet.ReadAdditionalFiles(options.CurrentValue, environment.ContentRootPath);
            var fingerprint = SigningKeySet.ComputeFingerprint(files);

            if (fingerprint != _fileFingerprint)
            {
                var fileKeys = SigningKeySet.ParsePublishedOnly(files);
                _discarded.AddRange(_fileKeys);
                _fileKeys = fileKeys;
                _fileFingerprint = fingerprint;
            }

            _fileLoadFailure = null;
        }
        catch (InvalidOperationException exception)
        {
            _fileLoadFailure = $"The key files of 'Authora:Oidc:AdditionalKeyPaths' could not be loaded: {exception.Message}";
            logger.AdditionalKeyFilesLoadFailed(exception);
        }

        return _fileKeys;
    }

    private void DiscardUnpublished(List<ManagedSigningKey> keys)
    {
        foreach (var entry in _loaded.Where(entry => keys.All(key => key.Id != entry.Key.Id)).ToList())
        {
            _loaded.Remove(entry.Key);
            _discarded.Add(entry.Value);
        }
    }
}

/// <summary>
///     The keys and the schedule an instance loaded last. Never changed: a load creates a new one, so a request
///     always sees a consistent set.
/// </summary>
/// <param name="SigningKey">The key that signs, or null if there is none or it cannot be decrypted.</param>
/// <param name="PublishedKeys">The keys of the JWKS, the signing key first.</param>
/// <param name="ActiveKeyId">The kid of the active key, or null if there is none.</param>
/// <param name="ActiveKeyUnreadable">Whether the active key cannot be decrypted by this instance.</param>
/// <param name="ActiveSince">When the active key activated, or null.</param>
/// <param name="HasNextKey">Whether a next key is published.</param>
/// <param name="LoadFailure">The reason the last load failed, or null.</param>
/// <param name="LoadedAt">The point in time (UTC) the keys were loaded for.</param>
public sealed record SigningKeySnapshot(
    SigningKey? SigningKey,
    IReadOnlyList<SigningKey> PublishedKeys,
    string? ActiveKeyId,
    bool ActiveKeyUnreadable,
    DateTime? ActiveSince,
    bool HasNextKey,
    string? LoadFailure,
    DateTime? LoadedAt)
{
    /// <summary>
    ///     Before the first load.
    /// </summary>
    public static SigningKeySnapshot Empty { get; } = new(null, [], null, false, null, false, null, null);
}
