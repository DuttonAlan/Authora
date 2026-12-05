// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks that the sign-in page names the application the User signs in to, and only from what an administrator
///     configured, so a crafted link cannot name another application.
/// </summary>
/// <param name="factory">The Api under test.</param>
public sealed class SignInTargetTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task SignInPage_ForAuthorizationRequest_NamesClientAndOrigin()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        var html = await GetSignInPageAsync($"/oauth/authorize?client_id={clientId}&redirect_uri={Uri.EscapeDataString(redirectUri)}&response_type=code");

        Assert.Contains("<strong>Test Client</strong>", html, StringComparison.Ordinal);
        // Without a logo, the first letter of the name stands in.
        Assert.Contains("<span class=\"sign-in-target-monogram\" aria-hidden=\"true\">T</span>", html, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"sign-in-target-origin\">{new Uri(redirectUri).GetLeftPart(UriPartial.Authority)}</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignInPage_WithoutRedirectUri_UsesTheOnlyRegisteredOne()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        var html = await GetSignInPageAsync($"/oauth/authorize?client_id={clientId}&response_type=code");

        Assert.Contains(new Uri(redirectUri).GetLeftPart(UriPartial.Authority), html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignInPage_WithUnregisteredRedirectUri_NamesNoApplication()
    {
        var (clientId, _) = await factory.CreatePublicClientAsync("openid");

        var html = await GetSignInPageAsync($"/oauth/authorize?client_id={clientId}&redirect_uri={Uri.EscapeDataString("https://evil.example.com/callback")}");

        Assert.DoesNotContain("sign-in-target", html, StringComparison.Ordinal);
        Assert.DoesNotContain("evil.example.com</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignInPage_WithUnknownClient_NamesNoApplication()
    {
        var html = await GetSignInPageAsync($"/oauth/authorize?client_id={Guid.NewGuid()}");

        Assert.DoesNotContain("sign-in-target", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignInPage_WithoutReturnUrl_UsesDefaultBranding()
    {
        var html = await _client.GetStringAsync("/account/login", TestContext.Current.CancellationToken);

        Assert.DoesNotContain("sign-in-target", html, StringComparison.Ordinal);
        Assert.Contains("<title>Sign in – Authora</title>", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"powered-by\">Powered by", html, StringComparison.Ordinal);

        var css = await _client.GetStringAsync("/branding.css", TestContext.Current.CancellationToken);
        Assert.Contains("--accent: #3451b2;", css, StringComparison.Ordinal);
    }

    private async Task<string> GetSignInPageAsync(string returnUrl)
    {
        return await _client.GetStringAsync(
            $"/account/login?returnUrl={Uri.EscapeDataString(returnUrl)}",
            TestContext.Current.CancellationToken);
    }
}
