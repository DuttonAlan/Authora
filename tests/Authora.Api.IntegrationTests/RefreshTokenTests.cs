// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the rotation of Refresh Tokens: a failed refresh does not use up the token, and a token used by several
///     requests at the same time revokes the Grant.
/// </summary>
public sealed class RefreshTokenTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task Refresh_ThatFailsToSaveTheNewTokens_CanBeRepeated()
    {
        var (clientId, refreshToken) = await SignInAsync();

        // Fails after the old token was consumed, when the new Access Token is inserted.
        await ExecuteAsync("ALTER TABLE auth.access_tokens ADD CONSTRAINT test_no_inserts CHECK (false) NOT VALID");

        try
        {
            using var failed = await RefreshAsync(clientId, refreshToken);

            Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        }
        finally
        {
            await ExecuteAsync("ALTER TABLE auth.access_tokens DROP CONSTRAINT test_no_inserts");
        }

        using var repeated = await RefreshAsync(clientId, refreshToken);

        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
    }

    [Fact]
    public async Task ConcurrentRefreshes_OfTheSameToken_RevokeTheGrant()
    {
        var (clientId, refreshToken) = await SignInAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshAsync(clientId, refreshToken)));
        var succeeded = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var tokens = await succeeded.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        using var next = await RefreshAsync(clientId, tokens.GetProperty("refresh_token").GetString()!);

        Assert.Equal(HttpStatusCode.BadRequest, next.StatusCode);

        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    private async Task<(Guid ClientId, string RefreshToken)> SignInAsync()
    {
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var code = await AuthorizationCodeFlow.GetCodeAsync(
            _client,
            AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"),
            sessionToken);
        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);

        return (clientId, tokens.GetProperty("refresh_token").GetString()!);
    }

    private async Task<HttpResponseMessage> RefreshAsync(Guid clientId, string refreshToken)
    {
        using var content = new FormUrlEncodedContent(
        [
            new("grant_type", "refresh_token"),
            new("client_id", clientId.ToString()),
            new("refresh_token", refreshToken)
        ]);

        return await _client.PostAsync("/oauth/token", content, TestContext.Current.CancellationToken);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }
}
