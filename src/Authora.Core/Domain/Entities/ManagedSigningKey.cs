// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     A signing key Authora generated itself (automatic key management), with its schedule.
/// </summary>
/// <remarks>
///     <para>
///         Its state follows from its timestamps and those of the other keys: it is <em>next</em> before
///         <see cref="ActivatesAt"/>, <em>active</em> while it is the key with the latest <see cref="ActivatesAt"/> that
///         has passed, <em>retired</em> once a newer key took over (<see cref="RetiresAt"/>), and <em>removed</em> from
///         the JWKS at <see cref="RemovedAt"/>. A revoked key (<see cref="RevokedAt"/>) is removed at once.
///     </para>
///     <para>
///         The private key is stored encrypted with Data Protection (<see cref="ProtectedPrivateKey"/>) and deleted when
///         the key is removed. The public key stays for the audit trail until the cleanup deletes the row.
///     </para>
/// </remarks>
public sealed class ManagedSigningKey
{
    /// <summary>
    ///     Maximum length of <see cref="KeyId"/> (a JWK Thumbprint, Base64Url encoded: 43 characters).
    /// </summary>
    public const int KeyIdMaxLength = 64;

    /// <summary>
    ///     Maximum length of <see cref="Algorithm"/>.
    /// </summary>
    public const int AlgorithmMaxLength = 16;

    /// <summary>
    ///     Maximum length of <see cref="PublicKey"/> in bytes (the SubjectPublicKeyInfo of a 4096-bit RSA key has 550).
    /// </summary>
    public const int PublicKeyMaxLength = 2048;

    /// <summary>
    ///     Maximum length of <see cref="ProtectedPrivateKey"/> (a 4096-bit RSA key in PKCS#8 has about 2400 bytes,
    ///     encrypted and Base64Url encoded about 3400 characters).
    /// </summary>
    public const int ProtectedPrivateKeyMaxLength = 8192;

    /// <summary>
    ///     Used by EF Core to materialize a key from the database.
    /// </summary>
    private ManagedSigningKey()
    {
    }

    /// <summary>
    ///     Id of the key.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     The <c>kid</c> of the key: its JWK Thumbprint (RFC 7638).
    /// </summary>
    public string KeyId { get; private set; } = null!;

    /// <summary>
    ///     The JWS algorithm the key signs with, e.g. <c>RS256</c>.
    /// </summary>
    public string Algorithm { get; private set; } = null!;

    /// <summary>
    ///     The public key as DER-encoded SubjectPublicKeyInfo.
    /// </summary>
    public byte[] PublicKey { get; private set; } = null!;

    /// <summary>
    ///     The private key (PKCS#8), encrypted with Data Protection, or <see langword="null"/> once the key is removed.
    /// </summary>
    public string? ProtectedPrivateKey { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when the key was generated and published.
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) from which the key signs.
    /// </summary>
    public DateTime ActivatesAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when a newer key took over and this one stopped signing, or <see langword="null"/> while it
    ///     is next or active.
    /// </summary>
    public DateTime? RetiresAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when the key was removed from the JWKS, or <see langword="null"/> while it is published.
    /// </summary>
    public DateTime? RemovedAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when an administrator revoked the key, or <see langword="null"/>. A revoked key is removed
    ///     at the same time.
    /// </summary>
    public DateTime? RevokedAt { get; private set; }

    /// <summary>
    ///     Whether the key is still published in the JWKS.
    /// </summary>
    public bool IsPublished => RemovedAt is null;

    /// <summary>
    ///     Creates a key.
    /// </summary>
    /// <param name="keyId">The <c>kid</c>.</param>
    /// <param name="algorithm">The JWS algorithm.</param>
    /// <param name="publicKey">The public key as SubjectPublicKeyInfo.</param>
    /// <param name="protectedPrivateKey">The encrypted private key.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="activatesAt">From when the key signs (UTC), not before <paramref name="now"/>.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentException">Thrown when a value is missing or invalid.</exception>
    public static ManagedSigningKey Create(
        string keyId,
        string algorithm,
        byte[] publicKey,
        string protectedPrivateKey,
        DateTime now,
        DateTime activatesAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(keyId.Length, KeyIdMaxLength);
        ArgumentException.ThrowIfNullOrWhiteSpace(algorithm);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(algorithm.Length, AlgorithmMaxLength);
        ArgumentNullException.ThrowIfNull(publicKey);
        ArgumentOutOfRangeException.ThrowIfZero(publicKey.Length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(publicKey.Length, PublicKeyMaxLength);
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedPrivateKey);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(protectedPrivateKey.Length, ProtectedPrivateKeyMaxLength);
        UtcGuard.EnsureUtc(now);
        UtcGuard.EnsureUtc(activatesAt);

        if (activatesAt < now)
        {
            throw new ArgumentException("A key cannot activate before it is created.", nameof(activatesAt));
        }

        return new ManagedSigningKey
        {
            KeyId = keyId,
            Algorithm = algorithm,
            PublicKey = publicKey,
            ProtectedPrivateKey = protectedPrivateKey,
            CreatedAt = now,
            ActivatesAt = activatesAt
        };
    }

    /// <summary>
    ///     Whether the key signs or signed at a point in time, ignoring newer keys: published and activated.
    /// </summary>
    /// <param name="now">The point in time (UTC).</param>
    /// <returns><see langword="true"/> if the key is published and <see cref="ActivatesAt"/> has passed.</returns>
    public bool HasActivated(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        return IsPublished && ActivatesAt <= now;
    }

    /// <summary>
    ///     Lets a next key sign from now on, e.g. after the active key was revoked.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <exception cref="DomainValidationException">Thrown when the key is not a next key.</exception>
    public void ActivateNow(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        if (!IsPublished || ActivatesAt <= now)
        {
            throw new DomainValidationException("Only a key that has not activated yet can be activated.", nameof(ActivatesAt));
        }

        ActivatesAt = now;
    }

    /// <summary>
    ///     Records that a newer key took over. Does nothing if the key is already retired.
    /// </summary>
    /// <param name="retiresAt">When the newer key activated (UTC).</param>
    public void Retire(DateTime retiresAt)
    {
        UtcGuard.EnsureUtc(retiresAt);

        RetiresAt ??= retiresAt < ActivatesAt ? ActivatesAt : retiresAt;
    }

    /// <summary>
    ///     Removes the key from the JWKS and deletes its private key. Does nothing if it is already removed.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    public void Remove(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        if (!IsPublished)
        {
            return;
        }

        RemovedAt = now;
        ProtectedPrivateKey = null;
    }

    /// <summary>
    ///     Revokes the key: it is removed from the JWKS at once and its private key is deleted.
    /// </summary>
    /// <param name="now">The current point in time (UTC).</param>
    /// <exception cref="DomainValidationException">Thrown when the key is already removed.</exception>
    public void Revoke(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        if (!IsPublished)
        {
            throw new DomainValidationException("The key is no longer published.", nameof(RemovedAt));
        }

        if (ActivatesAt <= now)
        {
            Retire(now);
        }

        RevokedAt = now;
        Remove(now);
    }
}
