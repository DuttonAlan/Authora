// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Oidc;

/// <summary>
///     Settings of the keys Authora manages itself (<see cref="KeyManagementMode.Automatic"/>), bound from
///     <c>Authora:Oidc:AutomaticKeys</c>.
/// </summary>
/// <remarks>
///     A key is <em>next</em> for at least <see cref="PublishLead"/> (published, not signing), then <em>active</em> for
///     <see cref="RotationInterval"/> (the one key that signs), then <em>retired</em> for <see cref="RetainFor"/>
///     (published, not signing), and then removed from the JWKS.
/// </remarks>
public sealed class AutomaticKeysOptions
{
    /// <summary>
    ///     Smallest allowed <see cref="RotationInterval"/>.
    /// </summary>
    public static readonly TimeSpan MinRotationInterval = TimeSpan.FromDays(1);

    /// <summary>
    ///     Largest allowed <see cref="RotationInterval"/>.
    /// </summary>
    public static readonly TimeSpan MaxRotationInterval = TimeSpan.FromDays(365);

    /// <summary>
    ///     Smallest allowed <see cref="PublishLead"/>: twice the time Clients may cache the JWKS
    ///     (<see cref="JwksCacheDuration"/>).
    /// </summary>
    public static readonly TimeSpan MinPublishLead = TimeSpan.FromHours(2);

    /// <summary>
    ///     How long Clients may cache the JWKS (<c>Cache-Control: max-age</c> of the JWKS endpoint). Added to the
    ///     longest token lifetime for the smallest allowed <see cref="RetainFor"/>.
    /// </summary>
    public static readonly TimeSpan JwksCacheDuration = TimeSpan.FromHours(1);

    /// <summary>
    ///     The allowed <see cref="KeySize"/>s in bits.
    /// </summary>
    public static readonly IReadOnlyList<int> AllowedKeySizes = [2048, 3072, 4096];

    /// <summary>
    ///     How long a key signs before the next one takes over. Defaults to 90 days, between
    ///     <see cref="MinRotationInterval"/> and <see cref="MaxRotationInterval"/>.
    /// </summary>
    public TimeSpan RotationInterval { get; set; } = TimeSpan.FromDays(90);

    /// <summary>
    ///     How long a new key is published before it signs, so every Client that caches the JWKS knows it before the
    ///     first token signed with it arrives. Defaults to 2 days, at least <see cref="MinPublishLead"/> and less than
    ///     <see cref="RotationInterval"/>.
    /// </summary>
    public TimeSpan PublishLead { get; set; } = TimeSpan.FromDays(2);

    /// <summary>
    ///     How long a key stays published after it stopped signing, so the tokens it signed can still be validated.
    ///     Defaults to 2 days, at least the longest lifetime of a signed token plus <see cref="JwksCacheDuration"/>.
    /// </summary>
    public TimeSpan RetainFor { get; set; } = TimeSpan.FromDays(2);

    /// <summary>
    ///     Size in bits of new RSA keys: 2048, 3072 (the default) or 4096. Existing keys keep their size.
    /// </summary>
    public int KeySize { get; set; } = 3072;
}
