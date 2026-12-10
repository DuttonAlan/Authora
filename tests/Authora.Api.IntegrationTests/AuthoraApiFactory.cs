// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;

using Authora.Core.Abstractions;
using Authora.Core.Application.Account.SecondFactors;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Mfa;
using Authora.Infrastructure.BackchannelLogout;
using Authora.Infrastructure.ExternalSignIn;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Webhooks;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using Testcontainers.PostgreSql;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Runs the Api against a PostgreSQL container, and creates the Users, tokens and Sessions the tests need.
/// </summary>
public sealed class AuthoraApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Null for a factory that shares the database and the key directory of another one, which owns them.
    private readonly PostgreSqlContainer? _database;

    private readonly AuthoraApiFactory? _owner;

    private readonly string _keyDirectory;

    private bool _disposed;

    /// <summary>
    ///     The Issuer the Api is configured with.
    /// </summary>
    public const string Issuer = "https://localhost";

    /// <summary>
    ///     The address of the test clients. HTTPS, like in production: the antiforgery cookie is only issued over HTTPS.
    /// </summary>
    public static readonly Uri BaseAddress = new(Issuer);

    /// <summary>
    ///     Creates the factory. Clients created without options use <see cref="BaseAddress"/>.
    /// </summary>
    public AuthoraApiFactory()
    {
        _database = new PostgreSqlBuilder("postgres:18-alpine").Build();
        _keyDirectory = Directory.CreateTempSubdirectory("authora-tests-").FullName;
        ClientOptions.BaseAddress = BaseAddress;
    }

    /// <summary>
    ///     Creates a second instance of the Api for the same deployment as <paramref name="owner"/>: the same database,
    ///     signing keys and Data Protection keys, like several instances behind a load balancer. The owner starts and
    ///     removes them, so it must be initialized first and disposed last.
    /// </summary>
    /// <param name="owner">The factory whose database and keys are shared.</param>
    internal AuthoraApiFactory(AuthoraApiFactory owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        _owner = owner;
        _keyDirectory = owner._keyDirectory;
        AutomaticKeys = owner.AutomaticKeys;
        ClientOptions.BaseAddress = BaseAddress;
    }

    /// <summary>
    ///     Directory of the Data Protection keys, shared by the instances of a deployment.
    /// </summary>
    public string DataProtectionKeysPath => Path.Combine(_keyDirectory, "data-protection");

    /// <summary>
    ///     The shutdown timeout of the host, or null for the default of 30 seconds. Set before the host starts.
    /// </summary>
    public TimeSpan? ShutdownTimeout { get; set; }

    /// <summary>
    ///     Whether the Api manages its signing keys itself (<c>Authora:Oidc:KeyManagement</c> Automatic) instead of
    ///     using the key file at <see cref="SigningKeyPath"/>. The key file at <see cref="PreviousKeyPath"/> stays
    ///     published, like after switching from key files. The scheduled maintenance does not run during a test; tests
    ///     run it with the points in time they need. Set before the host starts.
    /// </summary>
    public bool AutomaticKeys { get; init; }

    /// <summary>
    ///     The connection string of the database, as its owner.
    /// </summary>
    internal string ConnectionString => _owner?.ConnectionString ?? _database!.GetConnectionString();

    /// <summary>
    ///     Path of the PEM file with the private key that signs ID Tokens.
    /// </summary>
    public string SigningKeyPath => Path.Combine(_keyDirectory, "signing-key.pem");

    /// <summary>
    ///     Path of the PEM file with the public key of a previous signing key, which is only published.
    /// </summary>
    public string PreviousKeyPath => Path.Combine(_keyDirectory, "previous-key.pem");

    /// <summary>
    ///     Receives the emails the Api sends instead of an SMTP server.
    /// </summary>
    public FakeEmailSender EmailSender { get; } = new();

    /// <summary>
    ///     A second factor of the Api next to the authenticator app. Users the tests enroll in it must complete it after
    ///     the password.
    /// </summary>
    public FakeSecondFactor SecondFactor { get; } = new();

    /// <summary>
    ///     Receives the Logout Tokens the Api sends to Back-Channel Logout URIs. The background delivery does not run in
    ///     the tests; they send due notifications with <see cref="DeliverBackchannelLogoutsAsync"/>.
    /// </summary>
    public FakeBackchannelLogoutHandler BackchannelLogoutHandler { get; } = new();

    /// <summary>
    ///     Receives the messages the Api sends to webhook URLs. The background delivery does not run in the tests; they
    ///     deliver with <see cref="DeliverWebhooksAsync"/>.
    /// </summary>
    public FakeWebhookReceiver WebhookReceiver { get; } = new();

    /// <summary>
    ///     Answers the requests of the Api to external identity providers. Tests create a provider each with
    ///     <see cref="FakeOidcProviderHandler.Create"/>.
    /// </summary>
    public FakeOidcProviderHandler ExternalProviders { get; } = new();

    /// <summary>
    ///     Creates an enabled identity provider for a fake provider, like the admin API does.
    /// </summary>
    /// <param name="provider">The fake provider.</param>
    /// <param name="name">The Name of the provider.</param>
    /// <returns>The Id and the Slug of the provider.</returns>
    public async Task<(Guid Id, string Slug)> CreateIdentityProviderAsync(FakeOidcProvider provider, string name = "Test IdP")
    {
        ArgumentNullException.ThrowIfNull(provider);

        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var protector = scope.ServiceProvider.GetRequiredService<IProviderSecretProtector>();

        var identityProvider = IdentityProvider.Create(name, $"idp-{Guid.NewGuid():N}"[..20], IdentityProviderPreset.Generic, provider.Issuer, provider.ClientId);
        identityProvider.Enable();

        if (provider.ClientSecret is not null)
        {
            identityProvider.SetProtectedClientSecret(protector.Protect(provider.ClientSecret));
        }

        context.IdentityProviders.Add(identityProvider);
        await context.SaveChangesAsync();

        return (identityProvider.Id, identityProvider.Slug);
    }

    /// <summary>
    ///     Links an account at an identity provider to a User, like linking at <c>/account/security</c> does.
    /// </summary>
    /// <param name="userId">The Id of the User.</param>
    /// <param name="providerId">The Id of the identity provider.</param>
    /// <param name="subject">The Subject of the account at the provider.</param>
    /// <returns>The Id of the link.</returns>
    public async Task<Guid> LinkExternalIdentityAsync(Guid userId, Guid providerId, string subject)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var identity = ExternalIdentity.Create(userId, providerId, subject, null, DateTime.UtcNow);
        context.ExternalIdentities.Add(identity);
        await context.SaveChangesAsync();

        return identity.Id;
    }

    /// <summary>
    ///     Sends one batch of due back-channel logout notifications, like the background delivery does.
    /// </summary>
    /// <param name="now">The point in time of the run, now by default.</param>
    /// <returns>The number of notifications claimed.</returns>
    public async Task<int> DeliverBackchannelLogoutsAsync(DateTime? now = null)
    {
        await using var scope = Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<BackchannelLogoutDeliverer>()
            .DeliverDueAsync(now ?? DateTime.UtcNow, TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Queues the audit events that are not matched yet, and sends the due deliveries to the webhooks, like the
    ///     background delivery does, batch after batch until nothing is left.
    /// </summary>
    /// <param name="now">The point in time of the run, now by default.</param>
    public async Task DeliverWebhooksAsync(DateTime? now = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        int handled;

        do
        {
            await using var scope = Services.CreateAsyncScope();
            handled = await scope.ServiceProvider.GetRequiredService<WebhookFanOut>().FanOutDueAsync(cancellationToken);
        }
        while (handled > 0);

        int claimed;

        do
        {
            await using var scope = Services.CreateAsyncScope();
            // Read after the fan-out, so the deliveries it just queued are due unless a test asks for a later run.
            claimed = await scope.ServiceProvider.GetRequiredService<WebhookDeliverer>().DeliverDueAsync(now ?? DateTime.UtcNow, cancellationToken);
        }
        while (claimed > 0);
    }

    public async ValueTask InitializeAsync()
    {
        if (_database is null)
        {
            // Shares the database and keys, which the owner set up.
            return;
        }

        using (var signingKey = RSA.Create(2048))
        using (var previousKey = RSA.Create(2048))
        {
            await File.WriteAllTextAsync(SigningKeyPath, signingKey.ExportPkcs8PrivateKeyPem());
            await File.WriteAllTextAsync(PreviousKeyPath, previousKey.ExportSubjectPublicKeyInfoPem());
        }

        await _database.StartAsync();

        // The Api does not apply migrations itself, and IdentitySeeder needs the tables at startup.
        var options = new DbContextOptionsBuilder<AuthoraContext>().UseNpgsql(ConnectionString).Options;

        await using var context = new AuthoraContext(options);
        await context.Database.MigrateAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        // Tests that stop the host themselves dispose it again in their cleanup.
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        await base.DisposeAsync();

        if (_database is not null)
        {
            await _database.DisposeAsync();

            Directory.Delete(_keyDirectory, recursive: true);
        }
    }

    /// <summary>
    ///     Creates a User who can sign in, with a Role that has the given Permissions.
    /// </summary>
    /// <param name="permissionNames">The Permissions of the Role of the User.</param>
    /// <returns>The Id of the User.</returns>
    public async Task<Guid> CreateUserAsync(params string[] permissionNames)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var role = Role.Create($"test-{Guid.NewGuid():N}", "Test");

        foreach (var permission in await context.Permissions.Where(permission => permissionNames.Contains(permission.Name)).ToListAsync())
        {
            role.GrantPermission(permission);
        }

        var user = CreateUser();
        user.AssignRole(role);

        context.AddRange(role, user);
        await context.SaveChangesAsync();

        return user.Id;
    }

    /// <summary>
    ///     Creates a User who can sign in on the sign-in page with a password.
    /// </summary>
    /// <param name="password">The password of the User.</param>
    /// <returns>The Id and the Email of the User.</returns>
    public async Task<(Guid Id, string Email)> CreateUserWithPasswordAsync(string password)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var user = CreateUser(passwordHasher.Hash(password));

        context.Users.Add(user);
        await context.SaveChangesAsync();

        return (user.Id, user.Email);
    }

    /// <summary>
    ///     Creates a User who can sign in, with the administrator Role.
    /// </summary>
    /// <returns>The Id of the User.</returns>
    public async Task<Guid> CreateAdministratorAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var user = CreateUser();
        user.AssignRole(await context.Roles.SingleAsync(role => role.Name == Role.AdministratorName));

        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user.Id;
    }

    /// <summary>
    ///     Removes all Roles of a User.
    /// </summary>
    /// <param name="userId">The Id of the User.</param>
    /// <returns>A Task that completes once the Roles are removed.</returns>
    public async Task RemoveRolesAsync(Guid userId)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var user = await context.Users.Include(user => user.Roles).SingleAsync(user => user.Id == userId);

        foreach (var role in user.Roles.ToList())
        {
            user.RemoveRole(role.Id);
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    ///     Issues an Access Token to a User, like the Authorization Code flow does.
    /// </summary>
    /// <param name="userId">The Id of the User.</param>
    /// <param name="scopes">The Scope Names of the token.</param>
    /// <param name="issuedAt">When the token was issued, now by default. The token is valid for one hour.</param>
    /// <param name="clientId">The Client the token is issued to, or null for a new Public Client.</param>
    /// <param name="authenticationMethods">How the User signed in for the token, the password only by default.</param>
    /// <param name="audience">
    ///     The audience of the token, by default the one of a request without <c>resource</c>: Authora if a Scope is a
    ///     System Scope, and every Client that serves one of the Scopes.
    /// </param>
    /// <param name="jwkThumbprint">The thumbprint of the key the token is bound to with DPoP, or null for a Bearer token.</param>
    /// <returns>The plain-text Access Token.</returns>
    public async Task<string> IssueAccessTokenAsync(
        Guid userId,
        IReadOnlyList<string> scopes,
        DateTime? issuedAt = null,
        Guid? clientId = null,
        IReadOnlyList<string>? authenticationMethods = null,
        IReadOnlyList<Guid>? audience = null,
        string? jwkThumbprint = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var secretGenerator = scope.ServiceProvider.GetRequiredService<ISecretGenerator>();
        var secretHasher = scope.ServiceProvider.GetRequiredService<ISecretHasher>();

        var now = issuedAt ?? DateTime.UtcNow;
        var user = await context.Users.SingleAsync(user => user.Id == userId);
        var client = clientId is null
            ? Client.Create("Test Client", ClientType.Public)
            : await context.Clients.SingleAsync(client => client.Id == clientId);

        var authorizationCode = AuthorizationCode.Create(
            secretHasher.Hash(secretGenerator.Generate()), client, user, Guid.NewGuid(), null, scopes, [], "test-challenge", null, now, authenticationMethods ?? [AuthenticationMethods.Password], now, TimeSpan.FromMinutes(1));
        var grant = Grant.Create(authorizationCode, now, TimeSpan.FromDays(1));

        if (audience is null)
        {
            var defaultAudience = new List<Guid>();

            if (await context.Scopes.AnyAsync(systemScope => systemScope.IsSystem && scopes.Contains(systemScope.Name)))
            {
                defaultAudience.Add(AuthoraResource.Id);
            }

            defaultAudience.AddRange(await scope.ServiceProvider.GetRequiredService<IClientRepository>().GetIdsOfClientsServingAnyScope(scopes.ToList()));
            audience = defaultAudience;
        }

        var token = secretGenerator.Generate();
        var accessToken = AccessToken.Create(grant.Id, secretHasher.Hash(token), scopes, audience, now, TimeSpan.FromHours(1));

        if (jwkThumbprint is not null)
        {
            accessToken.BindToKey(jwkThumbprint);
        }

        context.AddRange(authorizationCode, grant, accessToken);

        if (clientId is null)
        {
            context.Add(client);
        }

        await context.SaveChangesAsync();

        return token;
    }

    /// <summary>
    ///     Creates a Session for a User, like signing in does.
    /// </summary>
    /// <param name="userId">The Id of the User.</param>
    /// <param name="signedInAt">When the User signed in, now by default. The Session lasts one hour from then.</param>
    /// <param name="authenticationMethods">How the User signed in, the password only by default.</param>
    /// <returns>The plain-text Session token, the value of the Session cookie.</returns>
    public async Task<string> CreateSessionAsync(Guid userId, DateTime? signedInAt = null, IReadOnlyList<string>? authenticationMethods = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var secretGenerator = scope.ServiceProvider.GetRequiredService<ISecretGenerator>();
        var secretHasher = scope.ServiceProvider.GetRequiredService<ISecretHasher>();

        var user = await context.Users.SingleAsync(user => user.Id == userId);

        var token = secretGenerator.Generate();
        context.Sessions.Add(Session.Create(user, secretHasher.Hash(token), authenticationMethods ?? [AuthenticationMethods.Password], signedInAt ?? DateTime.UtcNow, TimeSpan.FromHours(1)));
        await context.SaveChangesAsync();

        return token;
    }

    /// <summary>
    ///     Sets up an authenticator app for a User, like confirming the setup does, with a set of recovery codes.
    /// </summary>
    /// <param name="userId">The Id of the User.</param>
    /// <returns>The secret of the app, to compute codes with <see cref="Totp"/>, and the recovery codes.</returns>
    public async Task<(byte[] Secret, IReadOnlyList<string> RecoveryCodes)> EnrollTotpAsync(Guid userId)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var protector = scope.ServiceProvider.GetRequiredService<ITotpSecretProtector>();
        var secretHasher = scope.ServiceProvider.GetRequiredService<ISecretHasher>();

        var now = DateTime.UtcNow;
        var secret = Totp.GenerateSecret();

        // Confirmed with a code of an earlier time step, so every current code can be used.
        var authenticator = TotpAuthenticator.Create(userId, protector.Protect(secret), now);
        authenticator.Confirm(Totp.GetTimeStep(now) - 10, now);
        context.Add(authenticator);

        var codes = Enumerable.Range(0, RecoveryCodeFormat.CountPerSet).Select(_ => RecoveryCodeFormat.Generate()).ToList();

        foreach (var code in codes)
        {
            RecoveryCodeFormat.TryNormalize(code, out var normalized);
            context.Add(RecoveryCode.Create(userId, secretHasher.Hash(normalized!), now));
        }

        await context.SaveChangesAsync();

        return (secret, codes);
    }

    /// <summary>
    ///     Creates an enabled Public Client with a Redirect URI that is allowed the given Scopes.
    /// </summary>
    /// <param name="scopeNames">The Names of existing Scopes, e.g. the seeded <c>openid</c>.</param>
    /// <returns>The Id and the Redirect URI of the Client.</returns>
    public async Task<(Guid ClientId, string RedirectUri)> CreatePublicClientAsync(params string[] scopeNames)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var redirectUri = $"https://{Guid.NewGuid():N}.example.com/callback";

        var client = Client.Create("Test Client", ClientType.Public);
        client.AddRedirectUri(redirectUri);

        foreach (var allowed in await context.Scopes.Where(allowed => scopeNames.Contains(allowed.Name)).ToListAsync())
        {
            client.AllowScope(allowed);
        }

        context.Clients.Add(client);
        await context.SaveChangesAsync();

        return (client.Id, redirectUri);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Not Development, so the bootstrap settings of appsettings.Development.json are not used.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", ConnectionString);

        // Shared by the instances of a deployment, see AuthoraInstances.
        builder.UseSetting("Authora:DataProtection:KeysPath", DataProtectionKeysPath);
        builder.UseSetting("Authora:OAuth:Issuer", Issuer);

        // The production checks apply to Testing too, and appsettings.json allows every host.
        builder.UseSetting("AllowedHosts", BaseAddress.Host);
        if (AutomaticKeys)
        {
            builder.UseSetting("Authora:Oidc:KeyManagement", "Automatic");
            builder.UseSetting("Authora:Oidc:SigningKeyPath", string.Empty);

            // Only the run at startup; the tests run the maintenance themselves. Small keys are generated faster.
            builder.UseSetting("Authora:Oidc:KeyReloadInterval", "01:00:00");
            builder.UseSetting("Authora:Oidc:AutomaticKeys:KeySize", "2048");
        }
        else
        {
            builder.UseSetting("Authora:Oidc:SigningKeyPath", SigningKeyPath);
        }

        builder.UseSetting("Authora:Oidc:AdditionalKeyPaths:0", PreviousKeyPath);

        // Most tests use administrators without a second factor; the tests of the requirement turn it on again.
        builder.UseSetting("Authora:Mfa:RequireForAdministrators", "false");

        // Clients created by a test must be allowed for CORS right away.
        builder.UseSetting("Authora:OAuth:CorsOriginsCacheDuration", "00:00:00");

        // All test requests share one IP address; the tests of the limit lower it again.
        builder.UseSetting("Authora:RateLimiting:PasswordResetPermitsPerMinute", "10000");
        builder.UseSetting("Authora:RateLimiting:SignInPermitsPerMinute", "10000");
        builder.UseSetting("Authora:RateLimiting:EmailVerificationPermitsPerMinute", "10000");
        builder.UseSetting("Authora:RateLimiting:AuditExportPermitsPerMinute", "10000");
        builder.UseSetting("Authora:RateLimiting:RegistrationPermitsPerMinute", "10000");

        builder.ConfigureTestServices(services =>
        {
            // No SMTP server: the emails are kept by the fake.
            services.Replace(ServiceDescriptor.Singleton<IEmailSender>(EmailSender));

            if (ShutdownTimeout is { } shutdownTimeout)
            {
                services.Configure<HostOptions>(options => options.ShutdownTimeout = shutdownTimeout);
            }

            // Only Users enrolled in the fake or in an authenticator app need a second factor; all others sign in with
            // the password only.
            services.AddSingleton<ISecondFactor>(SecondFactor);

            // Logout Tokens go to the fake, and only when a test sends them, so the tests decide when and how often.
            services.Remove(services.Single(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(BackchannelLogoutDeliveryService)));
            // Webhook messages go to the fake, and only when a test delivers them.
            services.Remove(services.Single(descriptor =>
                descriptor.ServiceType == typeof(IHostedService)
                && descriptor.ImplementationType == typeof(WebhookDeliveryService)));
            services.AddHttpClient(WebhookSender.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => WebhookReceiver)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);

            services.AddHttpClient(BackchannelLogoutDeliverer.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => BackchannelLogoutHandler)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);

            // Discovery, keys and tokens of external identity providers come from the fake.
            services.AddHttpClient(OidcRelyingParty.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => ExternalProviders)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        });
    }

    private static User CreateUser(string passwordHash = "not-a-password-hash")
    {
        // Only Users of CreateUserWithPasswordAsync sign in with their password.
        return User.Create($"{Guid.NewGuid():N}@example.com", "Test", "User", passwordHash);
    }
}
