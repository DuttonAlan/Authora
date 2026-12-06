// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Oidc;

/// <summary>
///     Settings of OpenID Connect, bound from the section <see cref="SectionName"/>.
/// </summary>
public sealed class OidcOptions
{
    /// <summary>
    ///     The configuration section of the settings.
    /// </summary>
    public const string SectionName = "Authora:Oidc";

    /// <summary>
    ///     Longest allowed <see cref="IdTokenLifetime"/>.
    /// </summary>
    public static readonly TimeSpan MaxIdTokenLifetime = TimeSpan.FromHours(1);

    /// <summary>
    ///     Where the signing keys come from: <see cref="KeyManagementMode.Files"/> (the default) or
    ///     <see cref="KeyManagementMode.Automatic"/>. Changing it needs a restart.
    /// </summary>
    public KeyManagementMode KeyManagement { get; set; } = KeyManagementMode.Files;

    /// <summary>
    ///     Path of a PEM file with the RSA private key (at least 2048 bits) that signs ID Tokens. Relative paths are
    ///     resolved against the content root. Required with <see cref="KeyManagementMode.Files"/>, not allowed with
    ///     <see cref="KeyManagementMode.Automatic"/>. The key is kept out of the database, so a copy of the
    ///     database cannot be used to forge ID Tokens. The file is reloaded when it changes, see
    ///     <see cref="KeyReloadInterval"/>.
    /// </summary>
    public string SigningKeyPath { get; set; } = string.Empty;

    /// <summary>
    ///     Paths of PEM files with further RSA keys that are published in the JWKS but never sign, for key rotation:
    ///     the next key before it signs, and the previous key until the ID Tokens it signed have expired.
    ///     Public keys are enough, of private keys only the public part is published. Also allowed with
    ///     <see cref="KeyManagementMode.Automatic"/>, to keep the last key file published after switching.
    /// </summary>
    public List<string> AdditionalKeyPaths { get; set; } = [];

    /// <summary>
    ///     The settings of <see cref="KeyManagementMode.Automatic"/>. Ignored with <see cref="KeyManagementMode.Files"/>.
    /// </summary>
    public AutomaticKeysOptions AutomaticKeys { get; set; } = new();

    /// <summary>
    ///     Lifetime of ID Tokens. Defaults to 5 minutes, at most <see cref="MaxIdTokenLifetime"/>. An ID Token is only
    ///     meant to be validated right after sign-in, not kept as a session.
    /// </summary>
    public TimeSpan IdTokenLifetime { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     Smallest allowed <see cref="KeyReloadInterval"/>.
    /// </summary>
    public static readonly TimeSpan MinKeyReloadInterval = TimeSpan.FromSeconds(10);

    /// <summary>
    ///     Largest allowed <see cref="KeyReloadInterval"/>.
    /// </summary>
    public static readonly TimeSpan MaxKeyReloadInterval = TimeSpan.FromHours(1);

    /// <summary>
    ///     How often the key files are checked for changes. A changed file or path is used from the next
    ///     check on, without a restart. With <see cref="KeyManagementMode.Automatic"/>, how often every instance
    ///     maintains the keys and reads them again from the database. Defaults to 1 minute, between
    ///     <see cref="MinKeyReloadInterval"/> and <see cref="MaxKeyReloadInterval"/>. Changing the interval itself
    ///     needs a restart.
    /// </summary>
    public TimeSpan KeyReloadInterval { get; set; } = TimeSpan.FromMinutes(1);
}
