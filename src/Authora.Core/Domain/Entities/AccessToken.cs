// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     Represents an Access Token. Most Access Tokens are opaque reference tokens: a random value without readable
///     content, which resource servers validate through the introspection endpoint (RFC 7662). A token meant for
///     exactly one API with <see cref="Enums.AccessTokenFormat.Jwt"/> is a signed JWT (RFC 9068) instead, which is
///     stored the same way.
/// </summary>
/// <remarks>
///     Because every introspection asks Authora, revoking the token or its <see cref="Entities.Grant"/>, disabling the
///     Client or rotating the <see cref="User.SecurityStamp"/> takes effect immediately. An API that checks a JWT
///     offline only notices when the token expires.
/// </remarks>
public sealed class AccessToken
{
    /// <summary>
    ///     Used by EF Core to materialize an Access Token from the database.
    /// </summary>
    private AccessToken()
    {
    }

    /// <summary>
    ///     Id of the Access Token.
    /// </summary>
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>
    ///     Id of the <see cref="Entities.Grant"/> the token belongs to.
    /// </summary>
    public Guid GrantId { get; private set; }

    /// <summary>
    ///     The <see cref="Entities.Grant"/> the token belongs to. Only set when it was loaded with the token.
    /// </summary>
    public Grant? Grant { get; private set; }

    /// <summary>
    ///     Hash of the token. The plain-text token is only sent to the Client and never stored.
    /// </summary>
    public SecretHash TokenHash { get; private set; } = null!;

    /// <summary>
    ///     The Scopes of the token, space-delimited. Always a subset of the Scopes of the Grant.
    /// </summary>
    public string Scope { get; private set; } = null!;

    /// <summary>
    ///     The audience of the token (RFC 8707): Ids of the Clients (APIs) it is meant for, and
    ///     <see cref="AuthoraResource.Id"/> if it is meant for Authora itself. Only these Clients, and the Client the
    ///     token was issued to, see it as active at introspection. Stored as Ids, so a changed Resource Identifier
    ///     does not orphan the token. Empty for tokens from before audiences were recorded.
    /// </summary>
    public IReadOnlyList<Guid> Audience { get; private set; } = [];

    /// <summary>
    ///     Point in time (UTC) when the token was issued.
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when the token expires.
    /// </summary>
    public DateTime ExpiresAt { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when the token was revoked, or <see langword="null"/> if it is not revoked.
    /// </summary>
    public DateTime? RevokedAt { get; private set; }

    /// <summary>
    ///     The JWK Thumbprint (RFC 7638) of the key the token is bound to with DPoP (RFC 9449, <c>cnf.jkt</c>), or
    ///     <see langword="null"/> for a Bearer token. A bound token is only accepted with a DPoP proof signed by that
    ///     key. Set via <see cref="BindToKey(string)"/>.
    /// </summary>
    public string? JwkThumbprint { get; private set; }

    /// <summary>
    ///     Whether the token is bound to a key with DPoP, see <see cref="JwkThumbprint"/>.
    /// </summary>
    public bool IsDpopBound => JwkThumbprint is not null;

    /// <summary>
    ///     The Scope Names of the token.
    /// </summary>
    public IReadOnlyList<string> Scopes => ScopeList.Split(Scope);

    /// <summary>
    ///     Creates a new Access Token.
    /// </summary>
    /// <param name="grantId">The Id of the Grant the token belongs to.</param>
    /// <param name="tokenHash">The hash of the token.</param>
    /// <param name="scopes">The Scope Names of the token.</param>
    /// <param name="audience">The Ids of the Clients the token is meant for, see <see cref="Audience"/>.</param>
    /// <param name="now">The current point in time (UTC).</param>
    /// <param name="lifetime">The lifetime of the token.</param>
    /// <param name="id">
    ///     The Id of the token, or <see langword="null"/> for a new one. Given for a JWT, whose <c>jti</c> is the Id and
    ///     must be known before the token, and so its hash, exists.
    /// </param>
    /// <returns>The created Access Token.</returns>
    /// <exception cref="ArgumentException">Thrown when a value is missing or invalid.</exception>
    public static AccessToken Create(
        Guid grantId,
        SecretHash tokenHash,
        IEnumerable<string> scopes,
        IEnumerable<Guid> audience,
        DateTime now,
        TimeSpan lifetime,
        Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);
        ArgumentNullException.ThrowIfNull(audience);
        UtcGuard.EnsureUtc(now);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);

        if (id == Guid.Empty)
        {
            throw new ArgumentException("The Id of an Access Token must not be empty.", nameof(id));
        }

        return new AccessToken
        {
            Id = id ?? Guid.CreateVersion7(),
            GrantId = grantId,
            TokenHash = tokenHash,
            Scope = ScopeList.Format(scopes),
            Audience = audience.Distinct().ToList(),
            CreatedAt = now,
            ExpiresAt = now + lifetime
        };
    }

    /// <summary>
    ///     Binds the token to the key of the DPoP proofs (RFC 9449) the Client sent with the token request.
    /// </summary>
    /// <param name="jwkThumbprint">The JWK Thumbprint of the public key, see <see cref="Domain.JwkThumbprint"/>.</param>
    /// <exception cref="ArgumentException">Thrown when the value is not a thumbprint.</exception>
    public void BindToKey(string jwkThumbprint)
    {
        Domain.JwkThumbprint.EnsureValid(jwkThumbprint, nameof(jwkThumbprint));

        JwkThumbprint = jwkThumbprint;
    }

    /// <summary>
    ///     Checks whether the token itself is neither revoked nor expired.
    /// </summary>
    /// <remarks>
    ///     Does not check the Grant, the Client or the User. Callers must check them as well.
    /// </remarks>
    /// <param name="now">The current point in time (UTC).</param>
    /// <returns><see langword="true"/> if the token is active.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="now"/> is not in UTC.</exception>
    public bool IsActive(DateTime now)
    {
        UtcGuard.EnsureUtc(now);

        return RevokedAt is null && ExpiresAt > now;
    }
}
