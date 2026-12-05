// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Authora.Core.Application.Authorization;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks that administrators can give an application a logo and links, which the sign-in and consent pages show,
///     and that only safe links and images are accepted.
/// </summary>
/// <param name="factory">The Api under test.</param>
public sealed class ClientPresentationTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    // A PNG of one transparent pixel.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    // Cookies are sent explicitly, see IdTokenTests.
    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task PresentationAndLogo_AreShownOnSignInAndConsentPages()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        using var links = await SendAsync(HttpMethod.Put, $"/api/clients/{clientId}/presentation", new
        {
            clientUri = "https://notes.example.com",
            policyUri = "https://notes.example.com/privacy",
            tosUri = "https://notes.example.com/terms"
        });
        Assert.Equal(HttpStatusCode.NoContent, links.StatusCode);

        using var logo = await SendAsync(HttpMethod.Put, $"/api/clients/{clientId}/logo", new { image = Convert.ToBase64String(Png) });
        Assert.Equal(HttpStatusCode.NoContent, logo.StatusCode);

        using var get = await SendAsync(HttpMethod.Get, $"/api/clients/{clientId}", null, PermissionNames.Clients.Read);
        var client = await get.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("https://notes.example.com/privacy", client.GetProperty("policyUri").GetString());
        var logoUrl = client.GetProperty("logoUrl").GetString();
        Assert.Matches($"^/clients/{clientId}/logo\\?v=[0-9a-f]{{16}}$", logoUrl);

        // The logo is public, like the name of the application.
        using var served = await _client.GetAsync(logoUrl, TestContext.Current.CancellationToken);
        Assert.Equal("image/png", served.Content.Headers.ContentType?.MediaType);

        // The sign-in page names the application with its logo and links.
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        var returnUrl = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("/oauth/authorize", parameters);
        var signIn = await _client.GetStringAsync($"/account/login?returnUrl={Uri.EscapeDataString(returnUrl)}", TestContext.Current.CancellationToken);
        Assert.Contains($"<img class=\"sign-in-target-logo\" src=\"{logoUrl}\" alt=\"\" />", signIn, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://notes.example.com\" target=\"_blank\" rel=\"noopener noreferrer\"><strong>Test Client</strong></a>", signIn, StringComparison.Ordinal);
        Assert.Contains("href=\"https://notes.example.com/terms\"", signIn, StringComparison.Ordinal);

        // So does the consent screen.
        var userId = await factory.CreateUserAsync();
        var sessionToken = await factory.CreateSessionAsync(userId);
        using var consent = await AuthorizationCodeFlow.GetAsync(_client, parameters, sessionToken);
        var html = await consent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains($"<img class=\"consent-logo\" src=\"{logoUrl}\" alt=\"\" />", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://notes.example.com/privacy\" target=\"_blank\" rel=\"noopener noreferrer\">privacy policy</a>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://notes.example.com/privacy")]
    [InlineData("data:text/html,hello")]
    [InlineData("/privacy")]
    public async Task Presentation_WithUnsafeLink_IsRejected(string policyUri)
    {
        var (clientId, _) = await factory.CreatePublicClientAsync("openid");

        using var response = await SendAsync(HttpMethod.Put, $"/api/clients/{clientId}/presentation", new { clientUri = (string?)null, policyUri, tosUri = (string?)null });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Logo_IsRemoved_AndDeletedWithItsClient()
    {
        var (clientId, _) = await factory.CreatePublicClientAsync("openid");
        using var set = await SendAsync(HttpMethod.Put, $"/api/clients/{clientId}/logo", new { image = Convert.ToBase64String(Png) });
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);

        using var remove = await SendAsync(HttpMethod.Delete, $"/api/clients/{clientId}/logo", null);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);

        using var removed = await _client.GetAsync($"/clients/{clientId}/logo", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);

        using var again = await SendAsync(HttpMethod.Put, $"/api/clients/{clientId}/logo", new { image = Convert.ToBase64String(Png) });
        using var delete = await SendAsync(HttpMethod.Delete, $"/api/clients/{clientId}", null, PermissionNames.Clients.Delete);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AuthoraContext>().ClientLogos
            .AnyAsync(logo => logo.ClientId == clientId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Logo_ForUnknownClient_IsNotFound()
    {
        using var response = await SendAsync(HttpMethod.Put, $"/api/clients/{Guid.NewGuid()}/logo", new { image = Convert.ToBase64String(Png) });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, string permission = PermissionNames.Clients.Update)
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
}
