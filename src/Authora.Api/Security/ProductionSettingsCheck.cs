// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.BackchannelLogout;
using Authora.Core.Application.Email;
using Authora.Core.Application.ExternalSignIn;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.Webhooks;

namespace Authora.Api.Security;

/// <summary>
///     Checks at startup that a deployed environment is configured securely. Authora does not start
///     otherwise, so an insecure setting cannot go unnoticed.
/// </summary>
/// <remarks>
///     Only settings that are always wrong outside development are checked. Further requirements are described in
///     <c>docs/how-to/deploy-to-production.md</c>.
/// </remarks>
internal static class ProductionSettingsCheck
{
    /// <summary>
    ///     Whether the check applies to an environment: to every environment except Development. Naming the one
    ///     exception instead of Production means an environment named e.g. <c>Staging</c>, <c>Testing</c> or
    ///     <c>Prod</c> is checked too, instead of silently starting with insecure settings. The integration tests
    ///     run with secure settings, so they need no exception either.
    /// </summary>
    /// <param name="environment">The environment of the host.</param>
    /// <returns><see langword="true"/> if <see cref="Validate"/> must run.</returns>
    public static bool AppliesTo(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        return !environment.IsDevelopment();
    }

    /// <summary>
    ///     Checks the configuration.
    /// </summary>
    /// <param name="configuration">The configuration of the host.</param>
    /// <returns>The error messages, empty if the configuration is secure enough.</returns>
    public static IReadOnlyList<string> Validate(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var failures = new List<string>();

        // Links, Redirect URIs and the iss claim are built from the Issuer, so it must not be plain HTTP. Loopback
        // HTTP is only allowed for development.
        var issuer = configuration[$"{OAuthOptions.SectionName}:{nameof(OAuthOptions.Issuer)}"];

        if (Uri.TryCreate(issuer, UriKind.Absolute, out var issuerUri) && issuerUri.Scheme != Uri.UriSchemeHttps)
        {
            failures.Add($"'{OAuthOptions.SectionName}:{nameof(OAuthOptions.Issuer)}' must use HTTPS outside Development.");
        }

        // Host filtering rejects requests for other host names, e.g. a forged Host header that ends up in a link.
        var allowedHosts = configuration["AllowedHosts"];

        if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts.Split(';').Any(host => host.Trim() == "*"))
        {
            failures.Add(
                "'AllowedHosts' must list the host names of Authora outside Development, e.g. 'auth.example.com', not '*'.");
        }

        // Email links contain one-time tokens, e.g. to reset a password, and the SMTP credentials are sent too, so
        // they must not travel in plain text.
        var emailHost = configuration[$"{EmailOptions.SectionName}:{nameof(EmailOptions.Host)}"];
        var tlsMode = configuration[$"{EmailOptions.SectionName}:{nameof(EmailOptions.TlsMode)}"];

        if (!string.IsNullOrWhiteSpace(emailHost)
            && Enum.TryParse<SmtpTlsMode>(tlsMode, ignoreCase: true, out var parsedTlsMode)
            && parsedTlsMode == SmtpTlsMode.None)
        {
            failures.Add(
                $"'{EmailOptions.SectionName}:{nameof(EmailOptions.TlsMode)}' must be {nameof(SmtpTlsMode.StartTls)} or "
                + $"{nameof(SmtpTlsMode.Implicit)} outside Development, not {nameof(SmtpTlsMode.None)}.");
        }

        // A Logout Token identifies the User and the Session, so it must not travel in plain text.
        var allowHttp = configuration[$"{BackchannelLogoutOptions.SectionName}:{nameof(BackchannelLogoutOptions.AllowHttp)}"];

        if (bool.TryParse(allowHttp, out var parsedAllowHttp) && parsedAllowHttp)
        {
            failures.Add($"'{BackchannelLogoutOptions.SectionName}:{nameof(BackchannelLogoutOptions.AllowHttp)}' must be false outside Development.");
        }

        // The token request carries the Client Secret, and the responses of providers the identity of the User.
        var externalAllowHttp = configuration[$"{ExternalSignInOptions.SectionName}:{nameof(ExternalSignInOptions.AllowHttp)}"];

        if (bool.TryParse(externalAllowHttp, out var parsedExternalAllowHttp) && parsedExternalAllowHttp)
        {
            failures.Add($"'{ExternalSignInOptions.SectionName}:{nameof(ExternalSignInOptions.AllowHttp)}' must be false outside Development.");
        }

        // A Resource Identifier names an API in token requests; outside Development APIs are reached over HTTPS.
        var resourceAllowHttp = configuration[$"{OAuthOptions.SectionName}:{nameof(OAuthOptions.AllowHttpResourceIdentifiers)}"];

        if (bool.TryParse(resourceAllowHttp, out var parsedResourceAllowHttp) && parsedResourceAllowHttp)
        {
            failures.Add($"'{OAuthOptions.SectionName}:{nameof(OAuthOptions.AllowHttpResourceIdentifiers)}' must be false outside Development.");
        }

        // Events of the audit log, with e-mail addresses and IP addresses, would be sent in plain text.
        var webhookAllowHttp = configuration[$"{WebhookOptions.SectionName}:{nameof(WebhookOptions.AllowHttp)}"];

        if (bool.TryParse(webhookAllowHttp, out var parsedWebhookAllowHttp) && parsedWebhookAllowHttp)
        {
            failures.Add($"'{WebhookOptions.SectionName}:{nameof(WebhookOptions.AllowHttp)}' must be false outside Development.");
        }

        // Automatic signing keys are encrypted with Data Protection. Keys kept in the home directory of a container are
        // lost on a restart, and with them every signing key.
        var keyManagement = configuration[$"{OidcOptions.SectionName}:{nameof(OidcOptions.KeyManagement)}"];
        var keysPath = configuration[$"{DataProtectionSettings.SectionName}:{nameof(DataProtectionSettings.KeysPath)}"];

        if (Enum.TryParse<KeyManagementMode>(keyManagement, ignoreCase: true, out var parsedKeyManagement)
            && parsedKeyManagement == KeyManagementMode.Automatic
            && string.IsNullOrWhiteSpace(keysPath))
        {
            failures.Add(
                $"'{DataProtectionSettings.SectionName}:{nameof(DataProtectionSettings.KeysPath)}' must be set outside Development "
                + $"while '{OidcOptions.SectionName}:{nameof(OidcOptions.KeyManagement)}' is {nameof(KeyManagementMode.Automatic)}: "
                + "the signing keys are encrypted with the Data Protection keys, so these must survive restarts and be shared by all instances.");
        }

        return failures;
    }
}
