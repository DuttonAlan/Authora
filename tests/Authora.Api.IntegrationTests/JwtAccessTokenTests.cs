// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Authora.Api.Authentication;
using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks JWT Access Tokens (RFC 9068): issued only for an audience of exactly one API that chose them, opaque
///     otherwise and for Authora itself; their header, claims, signature and capped lifetime; revocation at
///     introspection; refresh; and the settings in the admin API.
/// </summary>
/// <param name="factory">The Api under test.</param>
public sealed class JwtAccessTokenTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Secret = "jwt-access-token-test-secret-0123456789";

    private static readonly string AuthoraResourceIdentifier = $"{AuthoraApiFactory.Issuer}/api";

    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task ClientCredentials_SingleJwtApi_IssuesSignedJwt()
    {
        var read = await CreateScopeAsync();
        var (orders, ordersId) = await CreateApiAsync([read], AccessTokenFormat.Jwt);
        var clientId = await CreateServiceAsync(read);

        using var response = await RequestClientCredentialsAsync(clientId, read, orders);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tokens = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());

        var token = tokens.GetProperty("access_token").GetString()!;
        var (header, claims) = await AuthorizationCodeFlow.VerifyIdTokenAsync(_client, token);

        Assert.Equal("at+jwt", header.GetProperty("typ").GetString());
        Assert.Equal("RS256", header.GetProperty("alg").GetString());

        Assert.Equal(AuthoraApiFactory.Issuer, claims.GetProperty("iss").GetString());
        Assert.Equal(clientId.ToString(), claims.GetProperty("sub").GetString());
        Assert.Equal(orders, claims.GetProperty("aud").GetString());
        Assert.Equal(clientId.ToString(), claims.GetProperty("client_id").GetString());
        Assert.Equal(read, claims.GetProperty("scope").GetString());
        Assert.True(Guid.TryParse(claims.GetProperty("jti").GetString(), out _));
        Assert.Equal(
            tokens.GetProperty("expires_in").GetInt64(),
            claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64());

        // Without a User there is no sign-in, and identity claims never belong in an Access Token.
        Assert.False(claims.TryGetProperty("auth_time", out _));
        Assert.False(claims.TryGetProperty("amr", out _));
        Assert.False(claims.TryGetProperty("email", out _));

        // Stored as a hash like an opaque token, so the API can also introspect it.
        var introspection = await IntrospectAsync(ordersId, token);
        Assert.True(introspection.GetProperty("active").GetBoolean());
        Assert.Equal([orders], introspection.GetProperty("aud").EnumerateArray().Select(value => value.GetString()));
    }

    [Fact]
    public async Task OtherAudiences_GetOpaqueTokens()
    {
        var read = await CreateScopeAsync();
        var (orders, _) = await CreateApiAsync([read], AccessTokenFormat.Jwt);
        var (billing, _) = await CreateApiAsync([read], AccessTokenFormat.Jwt);
        var (opaqueApi, _) = await CreateApiAsync([read], AccessTokenFormat.Opaque);
        var clientId = await CreateServiceAsync(read);

        // Without resource, even when the only API serving the Scope chose JWTs.
        var withoutResource = await GetClientCredentialsTokenAsync(clientId, read);
        Assert.False(IsJwt(withoutResource));

        // Several APIs, even if all of them chose JWTs.
        Assert.False(IsJwt(await GetClientCredentialsTokenAsync(clientId, read, orders, billing)));

        // An API that kept opaque tokens.
        Assert.False(IsJwt(await GetClientCredentialsTokenAsync(clientId, read, opaqueApi)));

        // The JWT API alone.
        Assert.True(IsJwt(await GetClientCredentialsTokenAsync(clientId, read, orders)));
    }

    [Fact]
    public async Task AuthorizationCode_AuthoraAndRefresh()
    {
        var read = await CreateScopeAsync();
        var (orders, ordersId) = await CreateApiAsync([read], AccessTokenFormat.Jwt);
        var (clientId, redirectUri) = await CreateFirstPartyClientAsync("openid", read);
        var userId = await factory.CreateUserAsync();
        var signedInAt = DateTime.UtcNow.AddMinutes(-5);
        var sessionToken = await factory.CreateSessionAsync(
            userId,
            signedInAt,
            [AuthenticationMethods.Password, AuthenticationMethods.OneTimeCode]);

        // Authora is a resource as well, so the token stays opaque and works at UserInfo.
        var both = await GetCodeAsync(clientId, redirectUri, $"openid {read}", [orders, AuthoraResourceIdentifier], sessionToken);
        var bothTokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, both);
        Assert.False(IsJwt(bothTokens.GetProperty("access_token").GetString()!));

        var onlyAuthora = await GetCodeAsync(clientId, redirectUri, "openid", [AuthoraResourceIdentifier], sessionToken);
        var onlyAuthoraTokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, onlyAuthora);
        Assert.False(IsJwt(onlyAuthoraTokens.GetProperty("access_token").GetString()!));

        // Only the API: a JWT for the User.
        var code = await GetCodeAsync(clientId, redirectUri, $"openid {read}", [orders], sessionToken);
        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);
        var accessToken = tokens.GetProperty("access_token").GetString()!;

        Assert.True(tokens.TryGetProperty("id_token", out _));

        var (_, claims) = await AuthorizationCodeFlow.VerifyIdTokenAsync(_client, accessToken);

        Assert.Equal(userId.ToString(), claims.GetProperty("sub").GetString());
        Assert.Equal(clientId.ToString(), claims.GetProperty("client_id").GetString());
        Assert.Equal(orders, claims.GetProperty("aud").GetString());
        Assert.Equal(read, claims.GetProperty("scope").GetString());
        Assert.Equal(new DateTimeOffset(signedInAt).ToUnixTimeSeconds(), claims.GetProperty("auth_time").GetInt64());
        Assert.Equal(AuthenticationContextClasses.MultiFactor, claims.GetProperty("acr").GetString());
        Assert.Contains("otp", claims.GetProperty("amr").EnumerateArray().Select(value => value.GetString()));
        Assert.False(claims.TryGetProperty("email", out _));
        Assert.False(claims.TryGetProperty("sid", out _));

        // Not meant for Authora.
        using (var userInfo = await GetUserInfoAsync(accessToken))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, userInfo.StatusCode);
        }

        // Refresh issues a new JWT, with the same sign-in.
        using var refreshed = await RequestTokenAsync(
        [
            new("grant_type", "refresh_token"),
            new("client_id", clientId.ToString()),
            new("refresh_token", tokens.GetProperty("refresh_token").GetString()!)
        ]);

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);

        var refreshedTokens = await refreshed.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var refreshedAccessToken = refreshedTokens.GetProperty("access_token").GetString()!;
        var (refreshedHeader, refreshedClaims) = await AuthorizationCodeFlow.VerifyIdTokenAsync(_client, refreshedAccessToken);

        Assert.Equal("at+jwt", refreshedHeader.GetProperty("typ").GetString());
        Assert.NotEqual(claims.GetProperty("jti").GetString(), refreshedClaims.GetProperty("jti").GetString());
        Assert.Equal(claims.GetProperty("auth_time").GetInt64(), refreshedClaims.GetProperty("auth_time").GetInt64());
        Assert.Equal(userId.ToString(), refreshedClaims.GetProperty("sub").GetString());
        Assert.True((await IntrospectAsync(ordersId, refreshedAccessToken)).GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task Refresh_AfterTheApiWasDisabled_IssuesNoJwt()
    {
        var read = await CreateScopeAsync();
        var (orders, ordersId) = await CreateApiAsync([read], AccessTokenFormat.Jwt);
        var (clientId, redirectUri) = await CreateFirstPartyClientAsync("openid", read);
        var sessionToken = await factory.CreateSessionAsync(await factory.CreateUserAsync());

        var code = await GetCodeAsync(clientId, redirectUri, $"openid {read}", [orders], sessionToken);
        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);
        Assert.True(IsJwt(tokens.GetProperty("access_token").GetString()!));

        // Disabling the API revokes only the Grants issued to it, not this application's Grant that names it.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
            var api = await context.Clients.SingleAsync(client => client.Id == ordersId, TestContext.Current.CancellationToken);
            api.Disable();
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Without resource, the Grant's resources are used: the disabled API would accept a new JWT offline.
        using var refreshed = await RequestTokenAsync(
        [
            new("grant_type", "refresh_token"),
            new("client_id", clientId.ToString()),
            new("refresh_token", tokens.GetProperty("refresh_token").GetString()!)
        ]);

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);

        var refreshedTokens = await refreshed.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.False(IsJwt(refreshedTokens.GetProperty("access_token").GetString()!));
    }

    [Theory]
    [InlineData(3600, 300, 300)]
    [InlineData(120, 900, 120)]
    public async Task Lifetime_IsTheShorterOfClientAndApi(int clientTtl, int apiMaximum, int expected)
    {
        var read = await CreateScopeAsync();
        var (orders, _) = await CreateApiAsync([read], AccessTokenFormat.Jwt, apiMaximum);
        var clientId = await CreateServiceAsync([read], client => client.SetTokenLifetimes(clientTtl, Client.DefaultRefreshTokenTTL));

        using var response = await RequestClientCredentialsAsync(clientId, read, orders);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tokens = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(expected, tokens.GetProperty("expires_in").GetInt32());

        var claims = ReadClaims(tokens.GetProperty("access_token").GetString()!);
        Assert.Equal(expected, claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64());
    }

    [Fact]
    public async Task OpaqueApi_IgnoresTheMaximumLifetime()
    {
        var read = await CreateScopeAsync();
        var (orders, _) = await CreateApiAsync([read], AccessTokenFormat.Opaque, maxAccessTokenLifetime: 60);
        var clientId = await CreateServiceAsync(read);

        using var response = await RequestClientCredentialsAsync(clientId, read, orders);
        var tokens = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        Assert.Equal(Client.DefaultAccessTokenTTL, tokens.GetProperty("expires_in").GetInt32());
    }

    [Fact]
    public async Task RevokedToken_IsInactiveAtIntrospection()
    {
        var read = await CreateScopeAsync();
        var (orders, ordersId) = await CreateApiAsync([read], AccessTokenFormat.Jwt);
        var clientId = await CreateServiceAsync(read);

        var token = await GetClientCredentialsTokenAsync(clientId, read, orders);
        Assert.True((await IntrospectAsync(ordersId, token)).GetProperty("active").GetBoolean());

        using (var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/revoke") { Content = new FormUrlEncodedContent([new("token", token)]) })
        {
            request.Headers.Authorization = BasicAuthorization(clientId);
            using var revoked = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        }

        Assert.False((await IntrospectAsync(ordersId, token)).GetProperty("active").GetBoolean());
        Assert.False((await IntrospectAsync(clientId, token)).GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task RevokedGrant_MakesTheTokenInactiveAtIntrospection()
    {
        var read = await CreateScopeAsync();
        var (orders, ordersId) = await CreateApiAsync([read], AccessTokenFormat.Jwt);
        var clientId = await CreateServiceAsync(read);

        var token = await GetClientCredentialsTokenAsync(clientId, read, orders);
        var jti = Guid.Parse(ReadClaims(token).GetProperty("jti").GetString()!);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
            var accessToken = await context.AccessTokens.SingleAsync(accessToken => accessToken.Id == jti, TestContext.Current.CancellationToken);

            await scope.ServiceProvider.GetRequiredService<ITokenRepository>()
                .RevokeGrant(accessToken.GrantId, DateTime.UtcNow, TestContext.Current.CancellationToken);
        }

        Assert.False((await IntrospectAsync(ordersId, token)).GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task AdminApi_SetsTheFormatAndTheMaximumLifetime()
    {
        var adminToken = await factory.IssueAccessTokenAsync(await factory.CreateAdministratorAsync(), [AdminApiScope.Name]);
        var clientId = await CreateServiceAsync();
        var identifier = $"https://{Guid.NewGuid():N}.example.com/api";

        // Defaults of a Client.
        var initial = await GetClientAsync(clientId, adminToken);
        Assert.Equal("Opaque", initial.GetProperty("accessTokenFormat").GetString());
        Assert.Equal(Client.DefaultMaxAccessTokenLifetime, initial.GetProperty("maxAccessTokenLifetime").GetInt32());

        // Not without a Resource Identifier.
        using (var withoutIdentifier = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{clientId}", adminToken, new { accessTokenFormat = "Jwt" }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, withoutIdentifier.StatusCode);
        }

        using (var maximumWithoutIdentifier = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{clientId}", adminToken, new { maxAccessTokenLifetime = 300 }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, maximumWithoutIdentifier.StatusCode);
        }

        using (var set = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{clientId}", adminToken, new
        {
            resourceIdentifier = identifier,
            accessTokenFormat = "Jwt",
            maxAccessTokenLifetime = 300
        }))
        {
            Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
        }

        var updated = await GetClientAsync(clientId, adminToken);
        Assert.Equal("Jwt", updated.GetProperty("accessTokenFormat").GetString());
        Assert.Equal(300, updated.GetProperty("maxAccessTokenLifetime").GetInt32());

        var details = await GetAuditDetailsAsync(clientId, AuditEventTypes.Clients.Updated);
        Assert.Contains("Access Token format Jwt, maximum JWT Access Token lifetime 300 s", details, StringComparison.Ordinal);

        using (var tooLong = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{clientId}", adminToken, new { maxAccessTokenLifetime = Client.MaxAccessTokenTTL + 1 }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        }

        using (var unknown = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{clientId}", adminToken, new { accessTokenFormat = "Paseto" }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        }

        // Removing the Resource Identifier resets both.
        using (var cleared = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{clientId}", adminToken, new { resourceIdentifier = string.Empty }))
        {
            Assert.Equal(HttpStatusCode.NoContent, cleared.StatusCode);
        }

        var reset = await GetClientAsync(clientId, adminToken);
        Assert.Equal("Opaque", reset.GetProperty("accessTokenFormat").GetString());
        Assert.Equal(Client.DefaultMaxAccessTokenLifetime, reset.GetProperty("maxAccessTokenLifetime").GetInt32());
    }

    private static bool IsJwt(string token) => token.Split('.').Length == 3;

    private static JsonElement ReadClaims(string token)
    {
        return JsonSerializer.Deserialize<JsonElement>(Base64Url.DecodeFromChars(token.Split('.')[1]));
    }

    private async Task<string> CreateScopeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var name = $"jwt{Guid.NewGuid():N}.read";
        context.Scopes.Add(Scope.Create(name, "Read"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return name;
    }

    private async Task<(string Identifier, Guid Id)> CreateApiAsync(
        string[] servedScopes,
        AccessTokenFormat format,
        int maxAccessTokenLifetime = Client.DefaultMaxAccessTokenLifetime)
    {
        var identifier = $"https://{Guid.NewGuid():N}.example.com/api";
        var id = await CreateConfidentialClientAsync(GrantTypes.AuthorizationCode, [], client =>
        {
            client.SetResourceIdentifier(identifier, allowHttp: false);
            client.SetAccessTokenFormat(format);
            client.SetMaxAccessTokenLifetime(maxAccessTokenLifetime);
        }, servedScopes);

        return (identifier, id);
    }

    private Task<Guid> CreateServiceAsync(params string[] allowedScopes)
    {
        return CreateServiceAsync(allowedScopes, _ => { });
    }

    private Task<Guid> CreateServiceAsync(string[] allowedScopes, Action<Client> configure)
    {
        return CreateConfidentialClientAsync(GrantTypes.ClientCredentials, allowedScopes, configure, []);
    }

    private async Task<Guid> CreateConfidentialClientAsync(
        GrantTypes grantTypes,
        string[] allowedScopes,
        Action<Client> configure,
        string[] servedScopes)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var secretHasher = scope.ServiceProvider.GetRequiredService<ISecretHasher>();

        var client = Client.Create("JWT test", ClientType.Confidential);
        client.SetAllowedGrantTypes(grantTypes);
        client.AddSecret(secretHasher.Hash(Secret), DateTime.UtcNow, expiresAt: null);

        foreach (var allowed in await context.Scopes.Where(allowed => allowedScopes.Contains(allowed.Name)).ToListAsync(TestContext.Current.CancellationToken))
        {
            client.AllowScope(allowed);
        }

        foreach (var served in await context.Scopes.Where(served => servedScopes.Contains(served.Name)).ToListAsync(TestContext.Current.CancellationToken))
        {
            client.ServeScope(served);
        }

        configure(client);

        context.Clients.Add(client);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return client.Id;
    }

    private async Task<(Guid ClientId, string RedirectUri)> CreateFirstPartyClientAsync(params string[] scopeNames)
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync(scopeNames);

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var client = await context.Clients.SingleAsync(client => client.Id == clientId, TestContext.Current.CancellationToken);

        client.SetFirstParty(true);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (clientId, redirectUri);
    }

    private async Task<string> GetCodeAsync(Guid clientId, string redirectUri, string scope, IReadOnlyList<string> resources, string sessionToken)
    {
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, scope)
            .Select(parameter => new KeyValuePair<string, string?>(parameter.Key, parameter.Value))
            .Concat(resources.Select(resource => new KeyValuePair<string, string?>("resource", resource)));

        using var request = new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString("/oauth/authorize", parameters));
        request.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}");

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

        return QueryHelpers.ParseQuery(response.Headers.Location!.Query)["code"].Single()!;
    }

    private async Task<HttpResponseMessage> RequestTokenAsync(IEnumerable<KeyValuePair<string, string>> form, Guid? basicClientId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/token") { Content = new FormUrlEncodedContent(form) };

        if (basicClientId is { } id)
        {
            request.Headers.Authorization = BasicAuthorization(id);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private Task<HttpResponseMessage> RequestClientCredentialsAsync(Guid clientId, string scope, params string[] resources)
    {
        var form = new List<KeyValuePair<string, string>> { new("grant_type", "client_credentials"), new("scope", scope) };
        form.AddRange(resources.Select(resource => new KeyValuePair<string, string>("resource", resource)));

        return RequestTokenAsync(form, clientId);
    }

    private async Task<string> GetClientCredentialsTokenAsync(Guid clientId, string scope, params string[] resources)
    {
        using var response = await RequestClientCredentialsAsync(clientId, scope, resources);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tokens = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        return tokens.GetProperty("access_token").GetString()!;
    }

    private async Task<JsonElement> IntrospectAsync(Guid callerId, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/introspect")
        {
            Content = new FormUrlEncodedContent([new("token", token)])
        };
        request.Headers.Authorization = BasicAuthorization(callerId);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> GetUserInfoAsync(string accessToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/oauth/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SendAdminAsync(HttpMethod method, string path, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<JsonElement> GetClientAsync(Guid clientId, string adminToken)
    {
        using var response = await SendAdminAsync(HttpMethod.Get, $"/api/clients/{clientId}", adminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private async Task<string> GetAuditDetailsAsync(Guid clientId, string type)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.AuditEvents
            .Where(auditEvent => auditEvent.TargetId == clientId.ToString() && auditEvent.Type == type)
            .OrderByDescending(auditEvent => auditEvent.Id)
            .Select(auditEvent => auditEvent.Details!)
            .FirstAsync(TestContext.Current.CancellationToken);
    }

    private static AuthenticationHeaderValue BasicAuthorization(Guid clientId)
    {
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{Secret}")));
    }
}
