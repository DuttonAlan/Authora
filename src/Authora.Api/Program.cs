// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using System.Text.Unicode;

using Authora.Api.AdminUi;
using Authora.Api.Appearance;
using Authora.Api.Auditing;
using Authora.Api.Authentication;
using Authora.Api.Authorization;
using Authora.Api.Commands;
using Authora.Api.ExceptionHandling;
using Authora.Api.HealthChecks;
using Authora.Api.Localization;
using Authora.Api.OAuth;
using Authora.Api.OpenApi;
using Authora.Api.Pages;
using Authora.Api.RateLimiting;
using Authora.Api.Security;
using Authora.Api.Telemetry;
using Authora.Core;
using Authora.Core.Abstractions;
using Authora.Core.Application.Account;
using Authora.Core.Application.AdminUi;
using Authora.Core.Application.Audit.Chain;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.BackchannelLogout;
using Authora.Core.Application.Email;
using Authora.Core.Application.ExternalSignIn;
using Authora.Core.Application.Localization;
using Authora.Core.Application.Mfa;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.OAuth.Dpop;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.Registration;
using Authora.Core.Application.Webhooks;
using Authora.Core.Telemetry;
using Authora.Infrastructure;
using Authora.Infrastructure.Cleanup;
using Authora.Infrastructure.HealthChecks;
using Authora.Infrastructure.Seeding;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.WebEncoders;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// The admin interface lives in Authora.AdminUi as static web assets under /admin/. A publish copies them to
// wwwroot/admin; run from the build output, in any environment and in tests, they are read from that project.
// Without the manifest of the build output, as in a publish, this does nothing.
builder.WebHost.UseStaticWebAssets();

builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen(options =>
{
    foreach (var xmlFile in Directory.EnumerateFiles(AppContext.BaseDirectory, "Authora.*.xml"))
    {
        options.IncludeXmlComments(xmlFile);
    }

    options.SupportNonNullableReferenceTypes();
    options.NonNullableReferenceTypesAsRequired();
    options.SchemaFilter<RecordValidationSchemaFilter>();

    options.AddSecurityDefinition(AuthorizeOperationFilter.SecuritySchemeName, new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "An Access Token of Authora with the Scope `authora.admin`, from `POST /oauth/token`."
    });
    options.OperationFilter<AuthorizeOperationFilter>();
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddRazorPages(options => options.Conventions.ConfigureFilter(new SecurityHeadersPageFilter()))
    .AddViewLocalization()
    // The messages of the forms are keys of the PageTexts, like every other text of the pages. Only the pages: the
    // validation messages of the Admin API stay as they are.
    .AddDataAnnotationsLocalization(options => options.DataAnnotationLocalizerProvider = (type, factory) =>
        type.Namespace?.StartsWith(typeof(AllowScriptsAttribute).Namespace!, StringComparison.Ordinal) == true
            ? factory.Create(typeof(PageTexts))
            : null!);

// The language of the pages, see PageLanguage.
builder.Services.AddPageLocalization();

// The pages are written in languages with letters beyond ASCII, e.g. German, which Razor would otherwise write as
// character references. Markup characters are encoded all the same.
builder.Services.Configure<WebEncoderOptions>(options => options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

// The antiforgery cookie of the sign-in and consent forms gets the same protection as the Session cookie: the
// __Host- prefix keeps subdomains from setting it, and Strict keeps it out of cross-site requests.
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "__Host-authora_antiforgery";
    options.Cookie.Path = "/";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.HttpOnly = true;
});

// Encrypts the antiforgery tokens and the cookies of the admin interface. Several instances must share the
// keys, and keys that are lost on a restart sign every administrator out, so production sets a shared directory and
// a certificate that encrypts the keys at rest.
var dataProtection = builder.Configuration.GetSection(DataProtectionSettings.SectionName).Get<DataProtectionSettings>()
    ?? new DataProtectionSettings();

builder.Services.AddSingleton<AdminUiCookies>();

// The secrets of authenticator apps are encrypted with the same keys, so the key ring must be kept and backed up.
builder.Services.AddSingleton<ITotpSecretProtector, DataProtectionTotpSecretProtector>();

// So are the Client Secrets of external identity providers, and the cookie of a sign-in through one.
builder.Services.AddSingleton<IProviderSecretProtector, DataProtectionProviderSecretProtector>();
builder.Services.AddSingleton<IWebhookSecretProtector, DataProtectionWebhookSecretProtector>();
builder.Services.AddSingleton<ExternalSignInCookie>();
builder.Services.AddSingleton<ExternalLinkCookie>();

// DPoP server nonces are protected with the same keys, so every instance that shares the key ring accepts them.
builder.Services.AddSingleton<IDpopNonceIssuer, DataProtectionDpopNonceIssuer>();

// So are the private signing keys Authora generates with 'Authora:Oidc:KeyManagement' set to Automatic.
builder.Services.AddSingleton<ISigningKeyProtector, DataProtectionSigningKeyProtector>();

builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
});

var forwardedHeaders = builder.Configuration.GetSection(ForwardedHeadersSettings.SectionName).Get<ForwardedHeadersSettings>()
    ?? new ForwardedHeadersSettings();
var startupFailures = forwardedHeaders.Validate().Concat(dataProtection.Validate()).ToList();

if (ProductionSettingsCheck.AppliesTo(builder.Environment))
{
    startupFailures.AddRange(ProductionSettingsCheck.Validate(builder.Configuration));
}

if (startupFailures.Count > 0)
{
    throw new InvalidOperationException(
        $"Authora is not configured securely:{Environment.NewLine}{string.Join(Environment.NewLine, startupFailures)}");
}

builder.Services.Configure<ForwardedHeadersOptions>(forwardedHeaders.Apply);
dataProtection.Apply(builder.Services.AddDataProtection().SetApplicationName("Authora"));

builder.Services.AddOptions<OAuthOptions>()
    .Bind(builder.Configuration.GetSection(OAuthOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<DpopOptions>()
    .Bind(builder.Configuration.GetSection(DpopOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<OidcOptions>()
    .Bind(builder.Configuration.GetSection(OidcOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<BackchannelLogoutOptions>()
    .Bind(builder.Configuration.GetSection(BackchannelLogoutOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<WebhookOptions>()
    .Bind(builder.Configuration.GetSection(WebhookOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<SignInOptions>()
    .Bind(builder.Configuration.GetSection(SignInOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<ExternalSignInOptions>()
    .Bind(builder.Configuration.GetSection(ExternalSignInOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<MfaOptions>()
    .Bind(builder.Configuration.GetSection(MfaOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<PasswordResetOptions>()
    .Bind(builder.Configuration.GetSection(PasswordResetOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<EmailVerificationOptions>()
    .Bind(builder.Configuration.GetSection(EmailVerificationOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<InvitationOptions>()
    .Bind(builder.Configuration.GetSection(InvitationOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<RegistrationOptions>()
    .Bind(builder.Configuration.GetSection(RegistrationOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<BootstrapOptions>()
    .Bind(builder.Configuration.GetSection(BootstrapOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<CleanupOptions>()
    .Bind(builder.Configuration.GetSection(CleanupOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<AuditChainOptions>()
    .Bind(builder.Configuration.GetSection(AuditChainOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<AdminUiOptions>()
    .Bind(builder.Configuration.GetSection(AdminUiOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<EmailOptions>()
    .Bind(builder.Configuration.GetSection(EmailOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<LocalizationOptions>()
    .Bind(builder.Configuration.GetSection(LocalizationOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddOptions<RateLimitOptions>()
    .Bind(builder.Configuration.GetSection(RateLimitOptions.SectionName))
    .ValidateOnStart();
builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<RateLimitOptions>, RateLimitOptionsValidator>());

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IAuditActorAccessor, HttpContextAuditActorAccessor>();
builder.Services.AddSingleton<ISignInDeviceAccessor, SignInDeviceCookie>();

// The Session cookie is only used by the sign-in and authorization pages. The admin API only accepts Access Tokens,
// see AuthorizationPolicies.
builder.Services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthenticationHandler.SchemeName, configureOptions: null)
    .AddScheme<AuthenticationSchemeOptions, AccessTokenAuthenticationHandler>(AccessTokenAuthenticationHandler.SchemeName, configureOptions: null);
builder.Services.AddAuthorization(options => options.AddAuthoraPolicies());
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, RecentAuthenticationHandler>();
builder.Services.AddScoped<IAuthorizationHandler, AdministratorMfaHandler>();
builder.Services.AddRateLimiter(options => options.AddAuthoraPolicies());

builder.Services.AddScoped<SignInTargetReader>();
builder.Services.AddScoped<Authora.Api.Pages.Account.SignInContinuation>();

// CORS only for the endpoints Clients call from a browser, see OAuthCorsPolicyProvider. Replaces the default provider,
// which AddControllers already registered.
builder.Services.AddCors();
builder.Services.Replace(ServiceDescriptor.Singleton<ICorsPolicyProvider, OAuthCorsPolicyProvider>());

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddAuthoraTelemetry(builder.Configuration);

var isRecovery = args is [RecoverAdministratorCommand.Name, ..];

if (isRecovery)
{
    // The SQL statements would bury the link the command prints.
    builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
}

var app = builder.Build();

// Run on the server with the configuration of Authora, next to a running instance: does its work and exits.
if (isRecovery)
{
    Environment.ExitCode = await RecoverAdministratorCommand.RunAsync(app.Services, args, Console.Out, Console.Error);
    await app.DisposeAsync();

    return;
}

// Creates the instruments of the Meter "Authora" now, so the gauges exist before the first request.
app.Services.GetRequiredService<AuthoraMetrics>();

// Not a startup failure, so a single instance that keeps its keys in the home directory still starts.
if (!app.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(dataProtection.KeysPath))
{
    app.Services.GetRequiredService<ILoggerFactory>()
        .CreateLogger(typeof(DataProtectionSettings).FullName!)
        .DataProtectionKeysNotShared();
}

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
}

// First, so the IP address and scheme of the client are known to everything after it, e.g. the rate limits and the
// audit log.
if (forwardedHeaders.IsEnabled)
{
    app.UseForwardedHeaders();
}

app.UseExceptionHandler();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseMiddleware<SecurityHeadersMiddleware>();

var adminUiEnabled = app.Services.GetRequiredService<IOptions<AdminUiOptions>>().Value.Enabled;

if (adminUiEnabled)
{
    // Serves /admin/index.html for "/admin/", and redirects "/admin" to "/admin/".
    app.UseDefaultFiles();
}
else
{
    // The files stay in wwwroot, so they must be hidden explicitly.
    app.UseWhen(
        context => context.Request.Path.StartsWithSegments(AdminUiOptions.Path, StringComparison.OrdinalIgnoreCase),
        branch => branch.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }));
}

app.UseStaticFiles();
app.UseCors();

if (adminUiEnabled)
{
    // Before the authentication, so the admin API sees the Access Token of the admin interface's cookie as a Bearer
    // token.
    app.UseMiddleware<AdminUiTokenMiddleware>();
}

app.UseAuthentication();
app.UseRateLimiter();

// After the authentication, which tells the language the signed-in User chose, and after the rate limits: choosing the
// language can read the form and a pushed request, which a rejected request must not cause.
app.UsePageLocalization();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapRazorPages();
app.MapBranding();

// Public, for load balancers and orchestrators: only the overall status (200 or 503).
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains(HealthCheckTags.Ready),
    ResponseWriter = HealthReportWriter.WriteStatusAsync
});

// The details reveal the schema version, so they need an admin Access Token with the Permission.
app.MapHealthChecks("/health/details", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains(HealthCheckTags.Ready),
    ResponseWriter = HealthReportWriter.WriteAsync
}).RequireAuthorization(AuthorizationPolicies.AdminApi, PermissionNames.Health.Read);

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = HealthReportWriter.WriteStatusAsync
});

await app.RunAsync();
