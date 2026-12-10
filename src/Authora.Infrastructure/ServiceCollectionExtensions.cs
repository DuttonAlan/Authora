// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.BackchannelLogout;
using Authora.Core.Application.Email;
using Authora.Core.Application.ExternalSignIn;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.Webhooks;
using Authora.Core.Telemetry;
using Authora.Infrastructure.Auditing;
using Authora.Infrastructure.BackchannelLogout;
using Authora.Infrastructure.Cleanup;
using Authora.Infrastructure.Email;
using Authora.Infrastructure.ExternalSignIn;
using Authora.Infrastructure.HealthChecks;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Persistence.Interceptors;
using Authora.Infrastructure.Persistence.Repositories;
using Authora.Infrastructure.Security;
using Authora.Infrastructure.Seeding;
using Authora.Infrastructure.Webhooks;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Authora.Infrastructure;

/// <summary>
///     Defines Extension Methods for the IServiceCollection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    ///     Registeres the Infrastructure to the Service Collection.
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <param name="configuration"></param>
    /// <returns></returns>
    public static IServiceCollection AddInfrastructure(this IServiceCollection serviceCollection, IConfiguration configuration)
    {
        serviceCollection.TryAddSingleton(TimeProvider.System);
        serviceCollection.AddSingleton<ModifiedAtInterceptor>();

        var connectionString = configuration.GetConnectionString("Database");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "The connection string 'Database' is not configured. Set 'ConnectionStrings:Database', "
                + "e.g. via the environment variable 'ConnectionStrings__Database'.");
        }

        serviceCollection.AddDbContext<AuthoraContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(connectionString);
            options.AddInterceptors(serviceProvider.GetRequiredService<ModifiedAtInterceptor>());
        });

        var automaticKeys = GetKeyManagement(configuration) == KeyManagementMode.Automatic;
        var healthChecks = serviceCollection.AddHealthChecks()
            .AddDbContextCheck<AuthoraContext>("database", tags: [HealthCheckTags.Ready])
            .AddCheck<MigrationsHealthCheck>("migrations", tags: [HealthCheckTags.Ready]);

        if (automaticKeys)
        {
            healthChecks.AddCheck<AutomaticSigningKeysHealthCheck>("signing-keys", tags: [HealthCheckTags.Ready]);
        }
        else
        {
            healthChecks.AddCheck<SigningKeysHealthCheck>("signing-keys", tags: [HealthCheckTags.Ready]);
        }

        healthChecks.AddCheck<ShutdownHealthCheck>("shutdown", tags: [HealthCheckTags.Ready]);

        serviceCollection.AddSingleton<ISecretGenerator, SecretGenerator>();
        serviceCollection.AddSingleton<ISecretHasher, Sha256SecretHasher>();
        serviceCollection.AddSingleton<IPasswordHasher, PasswordHasher>();
        serviceCollection.AddSingleton<IPasskeyRelyingParty, Fido2PasskeyRelyingParty>();
        serviceCollection.AddSingleton<IDpopProofReader, JwtDpopProofReader>();
        serviceCollection.AddTransient<ISigningKeyRepository, SigningKeyRepository>();
        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OidcOptions>, OidcSigningKeysValidator>());

        // The mode needs a restart to change, so only the services of the configured one are registered. The encryption
        // of the private keys (ISigningKeyProtector) comes from the host, which configures Data Protection.
        if (automaticKeys)
        {
            serviceCollection.AddSingleton<DatabaseSigningKeyProvider>();
            serviceCollection.AddSingleton<ISigningKeyProvider>(serviceProvider => serviceProvider.GetRequiredService<DatabaseSigningKeyProvider>());
            serviceCollection.AddSingleton<ISigningKeyReloader>(serviceProvider => serviceProvider.GetRequiredService<DatabaseSigningKeyProvider>());
            serviceCollection.AddHostedService<AutomaticSigningKeyService>();
        }
        else
        {
            serviceCollection.AddSingleton<PemSigningKeyProvider>();
            serviceCollection.AddSingleton<ISigningKeyProvider>(serviceProvider => serviceProvider.GetRequiredService<PemSigningKeyProvider>());
            serviceCollection.AddSingleton<ISigningKeyReloader>(serviceProvider => serviceProvider.GetRequiredService<PemSigningKeyProvider>());
            serviceCollection.AddHostedService<SigningKeyReloadService>();
        }

        // Disabled while Authora:Email:Host is not set, see IEmailSender.IsEnabled.
        // Counted for the metric authora.email.sent.
        serviceCollection.AddSingleton<SmtpEmailSender>();
        serviceCollection.AddSingleton<IEmailSender>(serviceProvider => new CountingEmailSender(
            serviceProvider.GetRequiredService<SmtpEmailSender>(),
            serviceProvider.GetRequiredService<AuthoraMetrics>()));
        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<EmailOptions>, EmailCertificateValidator>());
        serviceCollection.AddHostedService<EmailStatusService>();
        serviceCollection.AddSingleton<BackgroundEmailQueue>();
        serviceCollection.AddSingleton<IEmailQueue>(serviceProvider => serviceProvider.GetRequiredService<BackgroundEmailQueue>());
        serviceCollection.AddHostedService<BackgroundEmailDeliveryService>();
        serviceCollection.AddSingleton<BackgroundPasswordResetQueue>();
        serviceCollection.AddSingleton<IPasswordResetRequestQueue>(serviceProvider => serviceProvider.GetRequiredService<BackgroundPasswordResetQueue>());
        serviceCollection.AddHostedService<BackgroundPasswordResetService>();
        serviceCollection.AddSingleton<BackgroundRegistrationQueue>();
        serviceCollection.AddSingleton<IRegistrationRequestQueue>(serviceProvider => serviceProvider.GetRequiredService<BackgroundRegistrationQueue>());
        serviceCollection.AddHostedService<BackgroundRegistrationService>();

        // The actor comes from the host, e.g. the HTTP request, see IAuditActorAccessor.
        serviceCollection.AddScoped<IAuditLog, AuditLog>();
        serviceCollection.AddTransient<IApiRoleRepository, ApiRoleRepository>();
        serviceCollection.AddTransient<IAuditEventRepository, AuditEventRepository>();
        serviceCollection.AddTransient<IAuditChainRepository, AuditChainRepository>();
        serviceCollection.AddTransient<AuditChainSealer>();
        serviceCollection.AddHostedService<AuditChainSealingService>();

        serviceCollection.AddTransient<IAuthorizationCodeRepository, AuthorizationCodeRepository>();
        serviceCollection.AddTransient<IClientRepository, ClientRepository>();
        serviceCollection.AddTransient<IConsentRepository, ConsentRepository>();
        serviceCollection.AddTransient<IDpopProofRepository, DpopProofRepository>();
        serviceCollection.AddTransient<IEmailTokenRepository, EmailTokenRepository>();
        serviceCollection.AddTransient<IGroupRepository, GroupRepository>();
        serviceCollection.AddTransient<IMfaRepository, MfaRepository>();
        serviceCollection.AddTransient<IPasskeyRepository, PasskeyRepository>();
        serviceCollection.AddTransient<IPermissionRepository, PermissionRepository>();
        serviceCollection.AddTransient<IPushedAuthorizationRequestRepository, PushedAuthorizationRequestRepository>();
        serviceCollection.AddTransient<IRoleRepository, RoleRepository>();
        serviceCollection.AddTransient<IScopeRepository, ScopeRepository>();
        serviceCollection.AddTransient<IBrandingRepository, BrandingRepository>();
        serviceCollection.AddTransient<IClientLogoRepository, ClientLogoRepository>();
        serviceCollection.AddTransient<ISessionRepository, SessionRepository>();
        serviceCollection.AddTransient<ISignInChallengeRepository, SignInChallengeRepository>();
        serviceCollection.AddTransient<ISignInPolicyRepository, SignInPolicyRepository>();
        serviceCollection.AddTransient<IRegistrationPolicyRepository, RegistrationPolicyRepository>();
        serviceCollection.AddTransient<IEmailTemplateRepository, EmailTemplateRepository>();
        serviceCollection.AddTransient<IPendingRegistrationRepository, PendingRegistrationRepository>();
        serviceCollection.AddTransient<IEmailSignInCodeRepository, EmailSignInCodeRepository>();
        serviceCollection.AddTransient<IKnownDeviceRepository, KnownDeviceRepository>();
        serviceCollection.AddTransient<ITokenRepository, TokenRepository>();
        serviceCollection.AddTransient<IUserRepository, UserRepository>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<BootstrapOptions>, BootstrapOptionsValidator>());
        serviceCollection.AddTransient<IdentitySeeder>();

        serviceCollection.AddTransient<IBackchannelLogoutRepository, BackchannelLogoutRepository>();
        serviceCollection.AddTransient<BackchannelLogoutDeliverer>();
        serviceCollection.AddHostedService<BackchannelLogoutDeliveryService>();
        serviceCollection.AddHttpClient(BackchannelLogoutDeliverer.HttpClientName)
            .ConfigureHttpClient((serviceProvider, http) =>
                http.Timeout = serviceProvider.GetRequiredService<IOptions<BackchannelLogoutOptions>>().Value.Timeout)

            // A redirect is a failed delivery: the Logout Token must only reach the registered URI. The URI is set by
            // whoever manages Clients, so it may not reach into Authora's network unless allowed.
            .ConfigurePrimaryHttpMessageHandler(serviceProvider => PrivateNetworkGuard.CreateHandler(
                serviceProvider.GetRequiredService<IOptions<BackchannelLogoutOptions>>().Value.AllowPrivateNetworks));

        // Sign-in through external OpenID Connect identity providers: Authora is their Relying Party. A singleton, so
        // the discovery documents and keys of the providers are cached across requests.
        serviceCollection.AddTransient<IIdentityProviderRepository, IdentityProviderRepository>();
        serviceCollection.AddTransient<IExternalIdentityRepository, ExternalIdentityRepository>();
        serviceCollection.AddSingleton<IOidcRelyingParty, OidcRelyingParty>();
        serviceCollection.AddHttpClient(OidcRelyingParty.HttpClientName)
            .ConfigureHttpClient((serviceProvider, http) =>
                http.Timeout = serviceProvider.GetRequiredService<IOptions<ExternalSignInOptions>>().Value.Timeout)

            // No redirects: every URL is checked for HTTPS before it is requested. The default proxy settings apply. The
            // Issuer is set by whoever manages providers, so it may not reach into Authora's network unless allowed.
            .ConfigurePrimaryHttpMessageHandler(serviceProvider => PrivateNetworkGuard.CreateHandler(
                serviceProvider.GetRequiredService<IOptions<ExternalSignInOptions>>().Value.AllowPrivateNetworks));

        serviceCollection.AddTransient<IWebhookRepository, WebhookRepository>();
        serviceCollection.AddTransient<WebhookFanOut>();
        serviceCollection.AddTransient<WebhookDeliverer>();
        serviceCollection.AddTransient<IWebhookSender, WebhookSender>();
        serviceCollection.AddHostedService<WebhookDeliveryService>();
        serviceCollection.AddHttpClient(WebhookSender.HttpClientName)
            .ConfigureHttpClient((serviceProvider, http) =>
                http.Timeout = serviceProvider.GetRequiredService<IOptions<WebhookOptions>>().Value.Timeout)

            // No redirects, and the URL is set by whoever manages webhooks, so it may not reach into Authora's network
            // unless allowed. The same guard as for Back-Channel Logout URIs.
            .ConfigurePrimaryHttpMessageHandler(serviceProvider => PrivateNetworkGuard.CreateHandler(
                serviceProvider.GetRequiredService<IOptions<WebhookOptions>>().Value.AllowPrivateNetworks));

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<CleanupOptions>, CleanupOptionsValidator>());
        serviceCollection.AddTransient<ExpiredDataCleaner>();
        serviceCollection.AddHostedService<ExpiredDataCleanupService>();

        return serviceCollection;
    }

    /// <summary>
    ///     Reads <see cref="OidcOptions.KeyManagement"/>. An invalid value is reported by the validation of the
    ///     settings; until then it counts as <see cref="KeyManagementMode.Files"/>.
    /// </summary>
    private static KeyManagementMode GetKeyManagement(IConfiguration configuration)
    {
        var value = configuration[$"{OidcOptions.SectionName}:{nameof(OidcOptions.KeyManagement)}"];

        return Enum.TryParse<KeyManagementMode>(value, ignoreCase: true, out var mode) && Enum.IsDefined(mode)
            ? mode
            : KeyManagementMode.Files;
    }
}
