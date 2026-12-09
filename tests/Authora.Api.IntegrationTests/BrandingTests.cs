// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks that administrators can change the appearance of the sign-in pages, only within the guard rails, and
///     that the pages, the stylesheet and the logo follow at once.
/// </summary>
public sealed class BrandingTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    // A PNG of one transparent pixel.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Update_ChangesPagesAndStylesheet_AndRecordsAuditEvent()
    {
        using var response = await SendAsync(HttpMethod.Put, "/api/branding", new
        {
            productName = "Acme Login",
            accentColor = "#1D4ED8",
            neutralTone = "Cool",
            cornerStyle = "Sharp",
            colorScheme = "Dark"
        }, PermissionNames.Branding.Update);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var get = await SendAsync(HttpMethod.Get, "/api/branding", null, PermissionNames.Branding.Read);
        var branding = await get.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("Acme Login", branding.GetProperty("productName").GetString());
        Assert.Equal("#1d4ed8", branding.GetProperty("accentColor").GetString());
        Assert.Equal("Cool", branding.GetProperty("neutralTone").GetString());
        Assert.Equal("Dark", branding.GetProperty("colorScheme").GetString());

        // The pages name the product and load the stylesheet of this version, which uses the new colors.
        var login = await _client.GetStringAsync("/account/login", TestContext.Current.CancellationToken);
        Assert.Contains("<title>Sign in – Acme Login</title>", login, StringComparison.Ordinal);
        Assert.Contains("<span>Acme Login</span>", login, StringComparison.Ordinal);
        Assert.Matches("href=\"/branding\\.css\\?v=[0-9a-f]{16}\"", login);

        var css = await _client.GetStringAsync("/branding.css", TestContext.Current.CancellationToken);
        Assert.Contains("--accent: #1d4ed8;", css, StringComparison.Ordinal);
        Assert.Contains("color-scheme: dark;", css, StringComparison.Ordinal);
        Assert.Contains("--radius: 2px;", css, StringComparison.Ordinal);

        // The admin interface gets the greys of the tone too, under its own names, light and dark as the system is.
        Assert.Contains("--bg: #f5f7fa;", css, StringComparison.Ordinal);
        Assert.Contains("--bg: #0f1217;", css, StringComparison.Ordinal);
        Assert.Contains("--text-2: #5a6270;", css, StringComparison.Ordinal);
        Assert.Contains("--line: #b9bfc9;", css, StringComparison.Ordinal);

        var audit = await GetLatestEventAsync(AuditEventTypes.Branding.Updated);
        Assert.Equal(AuditTargetTypes.Branding, audit.TargetType);
        Assert.Contains("Product name 'Acme Login', accent #1d4ed8", audit.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LayoutFooterAndBackground_AreShownOnThePages()
    {
        using var background = await SendAsync(HttpMethod.Put, "/api/branding/background", new { image = Convert.ToBase64String(Png) }, PermissionNames.Branding.Update);
        Assert.Equal(HttpStatusCode.NoContent, background.StatusCode);

        using var response = await SendAsync(HttpMethod.Put, "/api/branding", new
        {
            productName = "Acme Login",
            accentColor = "#3451b2",
            neutralTone = "Cool",
            cornerStyle = "Rounded",
            colorScheme = "System",
            layout = "Split",
            privacyUrl = "https://example.com/privacy",
            termsUrl = (string?)null,
            supportUrl = "mailto:help@example.com"
        }, PermissionNames.Branding.Update);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var login = await _client.GetStringAsync("/account/login", TestContext.Current.CancellationToken);
        Assert.Contains("<body class=\"flow-shell layout-split\">", login, StringComparison.Ordinal);
        Assert.Contains("<div class=\"flow-aside\" aria-hidden=\"true\">", login, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://example.com/privacy\" target=\"_blank\" rel=\"noopener noreferrer\">Privacy</a>", login, StringComparison.Ordinal);
        Assert.Contains("<a href=\"mailto:help@example.com\" target=\"_blank\" rel=\"noopener noreferrer\">Help</a>", login, StringComparison.Ordinal);
        Assert.DoesNotContain(">Terms</a>", login, StringComparison.Ordinal);

        // The stylesheet points to the background image, which Authora serves itself.
        var css = await _client.GetStringAsync("/branding.css", TestContext.Current.CancellationToken);
        Assert.Matches("--background-image: url\\(\"/branding/background\\?v=[0-9a-f]{16}\"\\);", css);

        using var image = await _client.GetAsync("/branding/background", TestContext.Current.CancellationToken);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);

        using var remove = await SendAsync(HttpMethod.Delete, "/api/branding/background", null, PermissionNames.Branding.Update);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Contains("--background-image: none;", await _client.GetStringAsync("/branding.css", TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DesignAndPattern_AreUsedByThePagesAndTheAdminInterface_UntilSetBack()
    {
        using var response = await SendAsync(HttpMethod.Put, "/api/branding", new
        {
            productName = "Acme Login",
            accentColor = "#3451b2",
            neutralTone = "Cool",
            cornerStyle = "Rounded",
            colorScheme = "Light",
            design = "Box",
            backgroundPattern = "Grid"
        }, PermissionNames.Branding.Update);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var get = await SendAsync(HttpMethod.Get, "/api/branding", null, PermissionNames.Branding.Read);
        var branding = await get.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("Box", branding.GetProperty("design").GetString());
        Assert.Equal("Grid", branding.GetProperty("backgroundPattern").GetString());

        // The pages load the Box stylesheet and name the color scheme the Branding fixed.
        var login = await _client.GetStringAsync("/account/login", TestContext.Current.CancellationToken);
        Assert.Contains("<html lang=\"en\" data-design=\"box\" data-scheme=\"light\" data-pattern=\"grid\">", login, StringComparison.Ordinal);
        Assert.Matches("href=\"/css/site-box\\.css\\?v=[^\"]+\"", login);

        // The admin interface reads the design from the stylesheet.
        var css = await _client.GetStringAsync("/branding.css", TestContext.Current.CancellationToken);
        Assert.Contains("--authora-design: box;", css, StringComparison.Ordinal);
        Assert.Contains("--authora-pattern: grid;", css, StringComparison.Ordinal);

        var audit = await GetLatestEventAsync(AuditEventTypes.Branding.Updated);
        Assert.Contains("design Box, pattern Grid", audit.Details, StringComparison.Ordinal);

        // Without a design and a pattern, the request sets the default ones again.
        using var reset = await SendAsync(HttpMethod.Put, "/api/branding", new
        {
            productName = "Acme Login",
            accentColor = "#3451b2",
            neutralTone = "Cool",
            cornerStyle = "Rounded",
            colorScheme = "Light"
        }, PermissionNames.Branding.Update);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        login = await _client.GetStringAsync("/account/login", TestContext.Current.CancellationToken);
        Assert.Contains("<html lang=\"en\">", login, StringComparison.Ordinal);
        Assert.DoesNotContain("site-box.css", login, StringComparison.Ordinal);
        css = await _client.GetStringAsync("/branding.css", TestContext.Current.CancellationToken);
        Assert.Contains("--authora-design: default;", css, StringComparison.Ordinal);
        Assert.Contains("--authora-pattern: none;", css, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OrganizationName_ReplacesAuthoraAtTheTop_ButPoweredByAuthoraStays()
    {
        using var update = await UpdateAsync("Acme Corporation", showSignInTarget: true);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        var login = await _client.GetStringAsync("/account/login", TestContext.Current.CancellationToken);
        Assert.Contains("<title>Sign in – Acme Corporation</title>", login, StringComparison.Ordinal);
        Assert.Contains("<span>Acme Corporation</span>", login, StringComparison.Ordinal);
        Assert.DoesNotContain("<span>Authora</span>", login, StringComparison.Ordinal);
        Assert.Contains("<p class=\"powered-by\">Powered by <a href=\"https://authora.alandutton.de/\" target=\"_blank\" rel=\"noopener noreferrer\">Authora</a></p>", login, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShowSignInTarget_HidesApplication_ButNotOnConsentScreen()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        var returnUrl = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("/oauth/authorize", parameters);
        var signInUrl = $"/account/login?returnUrl={Uri.EscapeDataString(returnUrl)}";

        using var hide = await UpdateAsync("Authora", showSignInTarget: false);
        Assert.Equal(HttpStatusCode.NoContent, hide.StatusCode);

        using var get = await SendAsync(HttpMethod.Get, "/api/branding", null, PermissionNames.Branding.Read);
        var branding = await get.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.False(branding.GetProperty("showSignInTarget").GetBoolean());

        var hidden = await _client.GetStringAsync(signInUrl, TestContext.Current.CancellationToken);
        Assert.DoesNotContain("sign-in-target", hidden, StringComparison.Ordinal);
        Assert.Contains("<p class=\"powered-by\">", hidden, StringComparison.Ordinal);

        // The consent screen still names the application: the User decides there whom to give access.
        var userId = await factory.CreateUserAsync();
        var sessionToken = await factory.CreateSessionAsync(userId);
        using var consent = await AuthorizationCodeFlow.GetAsync(_client, parameters, sessionToken);
        Assert.Contains("<strong>Test Client</strong> wants to access your account", await consent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);

        var audit = await GetLatestEventAsync(AuditEventTypes.Branding.Updated);
        Assert.Contains("application hidden", audit.Details, StringComparison.Ordinal);

        using var show = await UpdateAsync("Authora", showSignInTarget: true);
        Assert.Equal(HttpStatusCode.NoContent, show.StatusCode);

        var shown = await _client.GetStringAsync(signInUrl, TestContext.Current.CancellationToken);
        Assert.Contains("<div class=\"sign-in-target\">", shown, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://example.com/privacy")]
    public async Task Update_WithUnsafeFooterLink_IsRejected(string privacyUrl)
    {
        using var response = await SendAsync(HttpMethod.Put, "/api/branding", new
        {
            productName = "Authora",
            accentColor = "#3451b2",
            neutralTone = "Cool",
            cornerStyle = "Rounded",
            colorScheme = "System",
            layout = "Centered",
            privacyUrl
        }, PermissionNames.Branding.Update);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_WithTooLightAccent_IsRejectedWithReadableSuggestion()
    {
        using var response = await SendAsync(HttpMethod.Put, "/api/branding", new
        {
            productName = "Authora",
            accentColor = "#c5e1a5",
            neutralTone = "Warm",
            cornerStyle = "Rounded",
            colorScheme = "System"
        }, PermissionNames.Branding.Update);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("A darker shade such as #", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_WithReadPermissionOnly_IsForbidden()
    {
        using var response = await SendAsync(HttpMethod.Put, "/api/branding", new
        {
            productName = "Not allowed",
            accentColor = "#000000",
            neutralTone = "Warm",
            cornerStyle = "Rounded",
            colorScheme = "System"
        }, PermissionNames.Branding.Read);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Logo_IsServedWithItsVersion_UntilRemoved()
    {
        using var set = await SendAsync(HttpMethod.Put, "/api/branding/logo", new { image = Convert.ToBase64String(Png) }, PermissionNames.Branding.Update);
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);

        using var get = await SendAsync(HttpMethod.Get, "/api/branding", null, PermissionNames.Branding.Read);
        var logoUrl = (await get.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("logoUrl").GetString();
        Assert.NotNull(logoUrl);

        using var logo = await _client.GetAsync(logoUrl, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, logo.StatusCode);
        Assert.Equal("image/png", logo.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Png, await logo.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));

        // The address with the version never changes, so browsers may keep it.
        Assert.True(logo.Headers.CacheControl?.Public);
        Assert.Equal(TimeSpan.FromDays(365), logo.Headers.CacheControl?.MaxAge);

        Assert.Contains($"<img src=\"{logoUrl}\" alt=\"\" />", await _client.GetStringAsync("/account/login", TestContext.Current.CancellationToken), StringComparison.Ordinal);

        using var remove = await SendAsync(HttpMethod.Delete, "/api/branding/logo", null, PermissionNames.Branding.Update);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);

        using var removed = await _client.GetAsync("/branding/logo", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
        Assert.NotNull(await GetLatestEventAsync(AuditEventTypes.Branding.LogoRemoved));
    }

    [Fact]
    public async Task Logo_ThatIsSvg_IsRejected()
    {
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray();

        using var response = await SendAsync(HttpMethod.Put, "/api/branding/logo", new { image = Convert.ToBase64String(svg) }, PermissionNames.Branding.Update);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("PNG, JPEG or WebP", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Stylesheet_WithCurrentVersion_IsNotModifiedForItsETag()
    {
        using var first = await _client.GetAsync("/branding.css", TestContext.Current.CancellationToken);
        var etag = first.Headers.ETag;
        Assert.NotNull(etag);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/branding.css");
        request.Headers.IfNoneMatch.Add(etag);
        using var second = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    private Task<HttpResponseMessage> UpdateAsync(string productName, bool showSignInTarget)
    {
        return SendAsync(HttpMethod.Put, "/api/branding", new
        {
            productName,
            accentColor = "#3451b2",
            neutralTone = "Cool",
            cornerStyle = "Rounded",
            colorScheme = "System",
            showSignInTarget
        }, PermissionNames.Branding.Update);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, string permission)
    {
        var userId = await factory.CreateUserAsync(permission);
        var token = await factory.IssueAccessTokenAsync(userId, [AdminApiScope.Name]);

        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<AuditEvent> GetLatestEventAsync(string type)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents
            .Where(auditEvent => auditEvent.Type == type)
            .OrderByDescending(auditEvent => auditEvent.OccurredAt)
            .FirstAsync(TestContext.Current.CancellationToken);
    }
}
