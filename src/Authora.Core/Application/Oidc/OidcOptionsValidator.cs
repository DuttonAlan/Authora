// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.BackchannelLogout;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Oidc;

/// <summary>
///     Validates the <see cref="OidcOptions"/> at startup. The key files themselves are checked by the Infrastructure,
///     which loads them.
/// </summary>
public sealed class OidcOptionsValidator : IValidateOptions<OidcOptions>
{
    /// <summary>
    ///     The longest lifetime of anything signed with a signing key: ID Tokens (at most
    ///     <see cref="OidcOptions.MaxIdTokenLifetime"/>), JWT Access Tokens (at most <see cref="Client.MaxAccessTokenTTL"/>)
    ///     and Logout Tokens (<see cref="LogoutTokenIssuer.Lifetime"/>).
    /// </summary>
    /// <param name="options">The settings with the ID Token lifetime.</param>
    /// <returns>The longest lifetime.</returns>
    public static TimeSpan GetLongestSignedTokenLifetime(OidcOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        TimeSpan[] lifetimes = [options.IdTokenLifetime, TimeSpan.FromSeconds(Client.MaxAccessTokenTTL), LogoutTokenIssuer.Lifetime];

        return lifetimes.Max();
    }

    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, OidcOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        var section = OidcOptions.SectionName;

        if (!Enum.IsDefined(options.KeyManagement))
        {
            failures.Add($"'{section}:{nameof(OidcOptions.KeyManagement)}' must be {nameof(KeyManagementMode.Files)} or {nameof(KeyManagementMode.Automatic)}.");
        }

        if (options.KeyManagement == KeyManagementMode.Files && string.IsNullOrWhiteSpace(options.SigningKeyPath))
        {
            failures.Add(
                $"'{section}:{nameof(OidcOptions.SigningKeyPath)}' must be the path of a PEM file with an RSA "
                + "private key, e.g. via the environment variable 'Authora__Oidc__SigningKeyPath'. Create one with "
                + "'openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out signing-key.pem', or let Authora "
                + $"manage its keys with '{section}:{nameof(OidcOptions.KeyManagement)}' set to {nameof(KeyManagementMode.Automatic)}.");
        }

        if (options.KeyManagement == KeyManagementMode.Automatic && !string.IsNullOrWhiteSpace(options.SigningKeyPath))
        {
            failures.Add(
                $"'{section}:{nameof(OidcOptions.SigningKeyPath)}' must not be set while '{section}:{nameof(OidcOptions.KeyManagement)}' "
                + $"is {nameof(KeyManagementMode.Automatic)}: Authora generates its signing keys itself. To keep the last key file "
                + $"published after switching, list it in '{section}:{nameof(OidcOptions.AdditionalKeyPaths)}'.");
        }

        if (options.AdditionalKeyPaths.Any(string.IsNullOrWhiteSpace))
        {
            failures.Add($"'{section}:{nameof(OidcOptions.AdditionalKeyPaths)}' must not contain empty paths.");
        }

        if (options.IdTokenLifetime <= TimeSpan.Zero || options.IdTokenLifetime > OidcOptions.MaxIdTokenLifetime)
        {
            failures.Add(
                $"'{section}:{nameof(OidcOptions.IdTokenLifetime)}' must be greater than 0 "
                + $"and at most {OidcOptions.MaxIdTokenLifetime}.");
        }

        if (options.KeyReloadInterval < OidcOptions.MinKeyReloadInterval || options.KeyReloadInterval > OidcOptions.MaxKeyReloadInterval)
        {
            failures.Add(
                $"'{section}:{nameof(OidcOptions.KeyReloadInterval)}' must be between "
                + $"{OidcOptions.MinKeyReloadInterval} and {OidcOptions.MaxKeyReloadInterval}.");
        }

        if (options.KeyManagement == KeyManagementMode.Automatic)
        {
            ValidateAutomaticKeys(options, failures);
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }

    private static void ValidateAutomaticKeys(OidcOptions options, List<string> failures)
    {
        var keys = options.AutomaticKeys;
        var section = $"{OidcOptions.SectionName}:{nameof(OidcOptions.AutomaticKeys)}";

        if (keys.RotationInterval < AutomaticKeysOptions.MinRotationInterval || keys.RotationInterval > AutomaticKeysOptions.MaxRotationInterval)
        {
            failures.Add(
                $"'{section}:{nameof(AutomaticKeysOptions.RotationInterval)}' must be between "
                + $"{AutomaticKeysOptions.MinRotationInterval} and {AutomaticKeysOptions.MaxRotationInterval}.");
        }

        if (keys.PublishLead < AutomaticKeysOptions.MinPublishLead || keys.PublishLead >= keys.RotationInterval)
        {
            failures.Add(
                $"'{section}:{nameof(AutomaticKeysOptions.PublishLead)}' must be at least {AutomaticKeysOptions.MinPublishLead} "
                + $"and less than '{section}:{nameof(AutomaticKeysOptions.RotationInterval)}'.");
        }

        var minRetainFor = GetLongestSignedTokenLifetime(options) + AutomaticKeysOptions.JwksCacheDuration;

        if (keys.RetainFor < minRetainFor)
        {
            failures.Add(
                $"'{section}:{nameof(AutomaticKeysOptions.RetainFor)}' must be at least {minRetainFor}: the longest lifetime of a "
                + $"signed token ({GetLongestSignedTokenLifetime(options)}, the cap of JWT Access Tokens) plus the time Clients cache "
                + $"the JWKS ({AutomaticKeysOptions.JwksCacheDuration}).");
        }

        if (!AutomaticKeysOptions.AllowedKeySizes.Contains(keys.KeySize))
        {
            failures.Add(
                $"'{section}:{nameof(AutomaticKeysOptions.KeySize)}' must be one of {string.Join(", ", AutomaticKeysOptions.AllowedKeySizes)}.");
        }
    }
}
