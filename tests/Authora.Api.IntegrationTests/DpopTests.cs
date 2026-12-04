// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Authora.Api.Authentication;
using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks DPoP (RFC 9449): proofs at the token endpoint bind Access Tokens, and the Refresh Tokens of Public
///     Clients, to the Client's key; invalid and replayed proofs are rejected; codes are bound with <c>dpop_jkt</c> or
///     a proof at the pushed authorization request endpoint; and Authora's own resources accept bound tokens only with
///     a proof of their key.
/// </summary>
/// <param name="factory">The Api under test.</param>
public sealed class DpopTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Secret = "dpop-test-secret-0123456789-abcdefghij";

    private const string TokenPath = "/oauth/token";

    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task ClientCredentials_WithProof_GetsBoundToken()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();

        using var response = await RequestClientCredentialsAsync(clientId, scope, key.CreateProof("POST", TokenPath));
        var tokens = await ReadJsonAsync(response, HttpStatusCode.OK);

        Assert.Equal("DPoP", tokens.GetProperty("token_type").GetString());

        // RFC 9449, Section 6.2: introspection names the type and the key.
        var introspection = await IntrospectAsync(clientId, tokens.GetProperty("access_token").GetString()!);
        Assert.True(introspection.GetProperty("active").GetBoolean());
        Assert.Equal("DPoP", introspection.GetProperty("token_type").GetString());
        Assert.Equal(key.Thumbprint, introspection.GetProperty("cnf").GetProperty("jkt").GetString());

        var details = await GetAuditDetailsAsync(clientId, AuditEventTypes.Clients.TokenIssued);
        Assert.Contains($"DPoP-bound to key {key.Thumbprint}", details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClientCredentials_WithoutProof_GetsBearerToken()
    {
        var (clientId, scope) = await CreateServiceAsync();

        using var response = await RequestClientCredentialsAsync(clientId, scope);
        var tokens = await ReadJsonAsync(response, HttpStatusCode.OK);

        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());

        var introspection = await IntrospectAsync(clientId, tokens.GetProperty("access_token").GetString()!);
        Assert.Equal("Bearer", introspection.GetProperty("token_type").GetString());
        Assert.False(introspection.TryGetProperty("cnf", out _));

        Assert.Contains("Bearer", await GetAuditDetailsAsync(clientId, AuditEventTypes.Clients.TokenIssued), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ES256")]
    [InlineData("ES384")]
    [InlineData("RS256")]
    [InlineData("PS256")]
    public async Task SupportedAlgorithm_IsAccepted(string algorithm)
    {
        using var key = DpopKey.Create(algorithm);
        var (clientId, scope) = await CreateServiceAsync();

        using var response = await RequestClientCredentialsAsync(clientId, scope, key.CreateProof("POST", TokenPath));
        var tokens = await ReadJsonAsync(response, HttpStatusCode.OK);

        var introspection = await IntrospectAsync(clientId, tokens.GetProperty("access_token").GetString()!);
        Assert.Equal(key.Thumbprint, introspection.GetProperty("cnf").GetProperty("jkt").GetString());
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("typ")]
    [InlineData("alg-none")]
    [InlineData("alg-hs256")]
    [InlineData("alg-other-curve")]
    [InlineData("htm")]
    [InlineData("htu-path")]
    [InlineData("htu-host")]
    [InlineData("iat-past")]
    [InlineData("iat-future")]
    [InlineData("iat-missing")]
    [InlineData("jti-missing")]
    [InlineData("jwk-missing")]
    [InlineData("jwk-private")]
    [InlineData("jwk-symmetric")]
    [InlineData("malformed")]
    public async Task InvalidProof_IsRejected(string defect)
    {
        using var key = DpopKey.Create();
        using var otherKey = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();

        var proof = defect switch
        {
            "signature" => key.CreateProof("POST", TokenPath, signWith: otherKey),
            "typ" => key.CreateProof("POST", TokenPath, change: (header, _) => header["typ"] = "JWT"),
            "alg-none" => key.CreateProof("POST", TokenPath, change: (header, _) => header["alg"] = "none"),
            "alg-hs256" => key.CreateProof("POST", TokenPath, change: (header, _) => header["alg"] = "HS256"),
            "alg-other-curve" => key.CreateProof("POST", TokenPath, change: (header, _) => header["alg"] = "ES384"),
            "htm" => key.CreateProof("GET", TokenPath),
            "htu-path" => key.CreateProof("POST", "/oauth/par"),
            "htu-host" => key.CreateProof("POST", TokenPath, change: (_, claims) => claims["htu"] = "https://evil.example.com/oauth/token"),
            "iat-past" => key.CreateProof("POST", TokenPath, change: (_, claims) => claims["iat"] = DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeSeconds()),
            "iat-future" => key.CreateProof("POST", TokenPath, change: (_, claims) => claims["iat"] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds()),
            "iat-missing" => key.CreateProof("POST", TokenPath, change: (_, claims) => claims.Remove("iat")),
            "jti-missing" => key.CreateProof("POST", TokenPath, change: (_, claims) => claims.Remove("jti")),
            "jwk-missing" => key.CreateProof("POST", TokenPath, change: (header, _) => header.Remove("jwk")),
            "jwk-private" => key.CreateProof("POST", TokenPath, change: (header, _) => header["jwk"] = key.PrivateJwk()),
            "jwk-symmetric" => key.CreateProof("POST", TokenPath, change: (header, _) => header["jwk"] = new JsonObject { ["kty"] = "oct", ["k"] = "c2VjcmV0" }),
            _ => "not-a-jwt"
        };

        using var response = await RequestClientCredentialsAsync(clientId, scope, proof);

        await AssertOAuthErrorAsync(response, "invalid_dpop_proof");

        // Nothing was issued.
        Assert.Empty(await GetAuditTypesAsync(clientId));
    }

    [Fact]
    public async Task TwoProofs_AreRejected()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();

        using var response = await RequestClientCredentialsAsync(
            clientId,
            scope,
            key.CreateProof("POST", TokenPath),
            key.CreateProof("POST", TokenPath));

        await AssertOAuthErrorAsync(response, "invalid_dpop_proof");
    }

    [Fact]
    public async Task HtuWithQueryAndUpperCaseHost_IsAccepted()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();

        // RFC 9449, Section 4.3: compared without query and fragment, after normalizing scheme and host.
        var proof = key.CreateProof("POST", TokenPath, change: (_, claims) => claims["htu"] = "HTTPS://LOCALHOST:443/oauth/token?x=1#y");

        using var response = await RequestClientCredentialsAsync(clientId, scope, proof);

        await ReadJsonAsync(response, HttpStatusCode.OK);
    }

    [Fact]
    public async Task IatWithFraction_IsAccepted()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();

        // RFC 7519, Section 2: a NumericDate may have a fraction.
        var proof = key.CreateProof("POST", TokenPath, change: (_, claims) => claims["iat"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0);

        using var response = await RequestClientCredentialsAsync(clientId, scope, proof);

        await ReadJsonAsync(response, HttpStatusCode.OK);
    }

    [Fact]
    public async Task ReplayedProof_IsRejectedAndAudited()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();
        var proof = key.CreateProof("POST", TokenPath);

        using (var first = await RequestClientCredentialsAsync(clientId, scope, proof))
        {
            await ReadJsonAsync(first, HttpStatusCode.OK);
        }

        using var replay = await RequestClientCredentialsAsync(clientId, scope, proof);

        var (_, description) = await AssertOAuthErrorAsync(replay, "invalid_dpop_proof");
        Assert.Contains("used before", description, StringComparison.Ordinal);

        var details = await GetAuditDetailsAsync(clientId, AuditEventTypes.OAuth.DpopProofReplayed);
        Assert.Contains(key.Thumbprint, details, StringComparison.Ordinal);
        Assert.DoesNotContain(proof, details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConcurrentRequestsWithTheSameProof_OnlyOneSucceeds()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();
        var proof = key.CreateProof("POST", TokenPath);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RequestClientCredentialsAsync(clientId, scope, proof)));

        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Equal(4, responses.Count(response => response.StatusCode == HttpStatusCode.BadRequest));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task ReplayedProof_AtAnotherInstance_IsRejected()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();
        var proof = key.CreateProof("POST", TokenPath);

        // A second instance with its own memory, sharing only the database.
        await using var otherInstance = factory.WithWebHostBuilder(_ => { });
        using var otherClient = otherInstance.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

        using (var first = await RequestClientCredentialsAsync(clientId, scope, proof))
        {
            await ReadJsonAsync(first, HttpStatusCode.OK);
        }

        using var replay = await PostTokenAsync(otherClient, ClientCredentialsForm(scope), clientId, proof);

        await AssertOAuthErrorAsync(replay, "invalid_dpop_proof");
    }

    [Fact]
    public async Task ClientThatRequiresDpop_IsRejectedWithoutProof()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync(client => client.SetRequiresDpop(true));

        using (var withoutProof = await RequestClientCredentialsAsync(clientId, scope))
        {
            await AssertOAuthErrorAsync(withoutProof, "invalid_dpop_proof");
        }

        using var withProof = await RequestClientCredentialsAsync(clientId, scope, key.CreateProof("POST", TokenPath));
        var tokens = await ReadJsonAsync(withProof, HttpStatusCode.OK);

        Assert.Equal("DPoP", tokens.GetProperty("token_type").GetString());
    }

    [Fact]
    public async Task RequiresDpop_CanBeSetThroughTheAdminApi()
    {
        var (clientId, _) = await CreateServiceAsync();
        var adminId = await factory.CreateUserAsync(PermissionNames.Clients.Read, PermissionNames.Clients.Update);
        var adminToken = await factory.IssueAccessTokenAsync(adminId, [AdminApiScope.Name]);

        using (var update = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{clientId}", adminToken, new { requiresDpop = true }))
        {
            Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        }

        using var get = await SendAdminAsync(HttpMethod.Get, $"/api/clients/{clientId}", adminToken);
        var client = await ReadJsonAsync(get, HttpStatusCode.OK);

        Assert.True(client.GetProperty("requiresDpop").GetBoolean());
        Assert.False(client.GetProperty("isAdminInterface").GetBoolean());
        Assert.Contains("DPoP required", await GetAuditDetailsAsync(clientId, AuditEventTypes.Clients.Updated), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequiresDpop_CannotBeSetForTheAdminInterface()
    {
        // The admin interface sends no proofs, so requiring them would lock every administrator out of it.
        var adminUiClientId = await GetAdminUiClientIdAsync();
        var adminId = await factory.CreateUserAsync(PermissionNames.Clients.Read, PermissionNames.Clients.Update);
        var adminToken = await factory.IssueAccessTokenAsync(adminId, [AdminApiScope.Name]);

        using (var update = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{adminUiClientId}", adminToken, new { requiresDpop = true }))
        {
            Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        }

        // Saving its other settings with the checkbox unticked still works.
        using (var unchanged = await SendAdminAsync(HttpMethod.Put, $"/api/clients/{adminUiClientId}", adminToken, new { requiresDpop = false }))
        {
            Assert.Equal(HttpStatusCode.NoContent, unchanged.StatusCode);
        }

        using var get = await SendAdminAsync(HttpMethod.Get, $"/api/clients/{adminUiClientId}", adminToken);
        var client = await ReadJsonAsync(get, HttpStatusCode.OK);

        Assert.False(client.GetProperty("requiresDpop").GetBoolean());
        Assert.True(client.GetProperty("isAdminInterface").GetBoolean());
    }

    [Fact]
    public async Task ClientThatRequiresDpop_CannotGetTheRedirectUriOfTheAdminInterface()
    {
        var (clientId, _) = await factory.CreatePublicClientAsync("openid");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
            var client = await context.Clients.SingleAsync(client => client.Id == clientId, TestContext.Current.CancellationToken);
            client.SetRequiresDpop(true);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var adminId = await factory.CreateUserAsync(PermissionNames.Clients.Update);
        var adminToken = await factory.IssueAccessTokenAsync(adminId, [AdminApiScope.Name]);

        using var add = await SendAdminAsync(
            HttpMethod.Post,
            $"/api/clients/{clientId}/redirect-uris",
            adminToken,
            new { uri = $"{AuthoraApiFactory.Issuer}/admin/callback" });

        Assert.Equal(HttpStatusCode.Conflict, add.StatusCode);
    }

    [Fact]
    public async Task PublicClient_RefreshTokenIsBoundToTheKey()
    {
        using var key = DpopKey.Create();
        using var otherKey = DpopKey.Create();
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var code = await GetCodeAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        using var exchange = await PostTokenAsync(_client, CodeForm(clientId, redirectUri, code), basicClientId: null, key.CreateProof("POST", TokenPath));
        var tokens = await ReadJsonAsync(exchange, HttpStatusCode.OK);
        var refreshToken = tokens.GetProperty("refresh_token").GetString()!;

        Assert.Equal("DPoP", tokens.GetProperty("token_type").GetString());

        // RFC 9449, Section 5: a bound Refresh Token is useless without the key, and is not consumed by the attempt.
        using (var withoutProof = await PostTokenAsync(_client, RefreshForm(clientId, refreshToken), basicClientId: null))
        {
            await AssertOAuthErrorAsync(withoutProof, "invalid_grant");
        }

        using (var withOtherKey = await PostTokenAsync(_client, RefreshForm(clientId, refreshToken), basicClientId: null, otherKey.CreateProof("POST", TokenPath)))
        {
            await AssertOAuthErrorAsync(withOtherKey, "invalid_grant");
        }

        using var refresh = await PostTokenAsync(_client, RefreshForm(clientId, refreshToken), basicClientId: null, key.CreateProof("POST", TokenPath));
        var refreshed = await ReadJsonAsync(refresh, HttpStatusCode.OK);

        Assert.Equal("DPoP", refreshed.GetProperty("token_type").GetString());

        // The new Refresh Token keeps the binding.
        using var next = await PostTokenAsync(_client, RefreshForm(clientId, refreshed.GetProperty("refresh_token").GetString()!), basicClientId: null);
        await AssertOAuthErrorAsync(next, "invalid_grant");
    }

    [Fact]
    public async Task PublicClient_WithoutProof_GetsBearerTokensAndAnUnboundRefreshToken()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var code = await GetCodeAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);
        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());

        using var refresh = await PostTokenAsync(_client, RefreshForm(clientId, tokens.GetProperty("refresh_token").GetString()!), basicClientId: null);
        var refreshed = await ReadJsonAsync(refresh, HttpStatusCode.OK);

        Assert.Equal("Bearer", refreshed.GetProperty("token_type").GetString());
    }

    [Fact]
    public async Task ConfidentialClient_RefreshTokenIsNotBound()
    {
        using var key = DpopKey.Create();
        var (clientId, redirectUri) = await CreateConfidentialWebClientAsync();
        var code = await GetCodeAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        using var exchange = await PostTokenAsync(_client, CodeForm(clientId, redirectUri, code), clientId, key.CreateProof("POST", TokenPath));
        var tokens = await ReadJsonAsync(exchange, HttpStatusCode.OK);

        Assert.Equal("DPoP", tokens.GetProperty("token_type").GetString());

        // The Client authenticates, so its Refresh Token needs no proof; without one, it gets a Bearer token.
        using var refresh = await PostTokenAsync(_client, RefreshForm(clientId, tokens.GetProperty("refresh_token").GetString()!), clientId);
        var refreshed = await ReadJsonAsync(refresh, HttpStatusCode.OK);

        Assert.Equal("Bearer", refreshed.GetProperty("token_type").GetString());
    }

    [Fact]
    public async Task DpopJkt_BindsTheCodeToTheKey()
    {
        using var key = DpopKey.Create();
        using var otherKey = DpopKey.Create();
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["dpop_jkt"] = key.Thumbprint;

        var code = await GetCodeAsync(parameters);
        var form = CodeForm(clientId, redirectUri, code);

        // Without the key the code is rejected, but not used up: a stolen code cannot spoil the Client's exchange.
        using (var response = await PostTokenAsync(_client, form, basicClientId: null))
        {
            await AssertOAuthErrorAsync(response, "invalid_grant");
        }

        using (var response = await PostTokenAsync(_client, form, basicClientId: null, otherKey.CreateProof("POST", TokenPath)))
        {
            await AssertOAuthErrorAsync(response, "invalid_grant");
        }

        // An invalid proof is rejected before the code is used as well.
        using (var response = await PostTokenAsync(_client, form, basicClientId: null, key.CreateProof("GET", TokenPath)))
        {
            await AssertOAuthErrorAsync(response, "invalid_dpop_proof");
        }

        using var exchange = await PostTokenAsync(_client, form, basicClientId: null, key.CreateProof("POST", TokenPath));
        var tokens = await ReadJsonAsync(exchange, HttpStatusCode.OK);

        Assert.Equal("DPoP", tokens.GetProperty("token_type").GetString());
    }

    [Fact]
    public async Task SpentBoundCode_WithoutTheKey_DoesNotRevokeTheGrant()
    {
        using var key = DpopKey.Create();
        using var otherKey = DpopKey.Create();
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["dpop_jkt"] = key.Thumbprint;

        var form = CodeForm(clientId, redirectUri, await GetCodeAsync(parameters));

        using var exchange = await PostTokenAsync(_client, form, basicClientId: null, key.CreateProof("POST", TokenPath));
        var tokens = await ReadJsonAsync(exchange, HttpStatusCode.OK);

        // Replaying the spent code without the key, or with another key, must not count as reuse.
        using (var replay = await PostTokenAsync(_client, form, basicClientId: null))
        {
            await AssertOAuthErrorAsync(replay, "invalid_grant");
        }

        using (var replay = await PostTokenAsync(_client, form, basicClientId: null, otherKey.CreateProof("POST", TokenPath)))
        {
            await AssertOAuthErrorAsync(replay, "invalid_grant");
        }

        Assert.DoesNotContain(AuditEventTypes.OAuth.AuthorizationCodeReused, await GetAuditTypesOfActorAsync(clientId));

        using var refresh = await PostTokenAsync(_client, RefreshForm(clientId, tokens.GetProperty("refresh_token").GetString()!), basicClientId: null, key.CreateProof("POST", TokenPath));
        await ReadJsonAsync(refresh, HttpStatusCode.OK);

        // The key holder replaying the code is still reuse, which revokes the Grant.
        using (var reuse = await PostTokenAsync(_client, form, basicClientId: null, key.CreateProof("POST", TokenPath)))
        {
            await AssertOAuthErrorAsync(reuse, "invalid_grant");
        }

        Assert.Contains(AuditEventTypes.OAuth.AuthorizationCodeReused, await GetAuditTypesOfActorAsync(clientId));
    }

    [Fact]
    public async Task SpentBoundRefreshToken_WithoutTheKey_DoesNotRevokeTheGrant()
    {
        using var key = DpopKey.Create();
        using var otherKey = DpopKey.Create();
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var code = await GetCodeAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"));

        using var exchange = await PostTokenAsync(_client, CodeForm(clientId, redirectUri, code), basicClientId: null, key.CreateProof("POST", TokenPath));
        var spent = (await ReadJsonAsync(exchange, HttpStatusCode.OK)).GetProperty("refresh_token").GetString()!;

        using var refresh = await PostTokenAsync(_client, RefreshForm(clientId, spent), basicClientId: null, key.CreateProof("POST", TokenPath));
        var current = (await ReadJsonAsync(refresh, HttpStatusCode.OK)).GetProperty("refresh_token").GetString()!;

        // A stolen, already rotated token without the key, or with the attacker's own key, must not end the Grant.
        using (var replay = await PostTokenAsync(_client, RefreshForm(clientId, spent), basicClientId: null))
        {
            await AssertOAuthErrorAsync(replay, "invalid_grant");
        }

        using (var replay = await PostTokenAsync(_client, RefreshForm(clientId, spent), basicClientId: null, otherKey.CreateProof("POST", TokenPath)))
        {
            await AssertOAuthErrorAsync(replay, "invalid_grant");
        }

        Assert.DoesNotContain(AuditEventTypes.OAuth.RefreshTokenReused, await GetAuditTypesOfActorAsync(clientId));

        using var next = await PostTokenAsync(_client, RefreshForm(clientId, current), basicClientId: null, key.CreateProof("POST", TokenPath));
        await ReadJsonAsync(next, HttpStatusCode.OK);
    }

    [Fact]
    public async Task InvalidDpopJkt_IsRejected()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["dpop_jkt"] = "not-a-thumbprint";

        var userId = await factory.CreateUserAsync();
        using var response = await AuthorizationCodeFlow.GetAsync(_client, parameters, await factory.CreateSessionAsync(userId));

        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

        var query = QueryHelpers.ParseQuery(response.Headers.Location!.Query);
        Assert.Equal("invalid_request", query["error"].Single());
    }

    [Fact]
    public async Task PushedRequestWithProof_BindsTheCodeToTheKey()
    {
        using var key = DpopKey.Create();
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        var unbound = await GetPushedCodeAsync(clientId, redirectUri, key.CreateProof("POST", "/oauth/par"));
        using (var response = await PostTokenAsync(_client, CodeForm(clientId, redirectUri, unbound), basicClientId: null))
        {
            await AssertOAuthErrorAsync(response, "invalid_grant");
        }

        var bound = await GetPushedCodeAsync(clientId, redirectUri, key.CreateProof("POST", "/oauth/par"));
        using var exchange = await PostTokenAsync(_client, CodeForm(clientId, redirectUri, bound), basicClientId: null, key.CreateProof("POST", TokenPath));

        Assert.Equal("DPoP", (await ReadJsonAsync(exchange, HttpStatusCode.OK)).GetProperty("token_type").GetString());
    }

    [Fact]
    public async Task PushedRequestWithProofOfAnotherKeyThanDpopJkt_IsRejected()
    {
        using var key = DpopKey.Create();
        using var otherKey = DpopKey.Create();
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");

        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["dpop_jkt"] = otherKey.Thumbprint;

        using var response = await PushAsync(parameters, key.CreateProof("POST", "/oauth/par"));

        await AssertOAuthErrorAsync(response, "invalid_dpop_proof");
    }

    [Fact]
    public async Task RequiredNonce_IsSentAndAccepted()
    {
        using var key = DpopKey.Create();
        var (clientId, scope) = await CreateServiceAsync();

        await using var withNonces = factory.WithWebHostBuilder(builder => builder.UseSetting("Authora:Dpop:RequireNonce", "true"));
        using var client = withNonces.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

        string nonce;

        // RFC 9449, Section 8: without a nonce, the error carries one.
        using (var withoutNonce = await PostTokenAsync(client, ClientCredentialsForm(scope), clientId, key.CreateProof("POST", TokenPath)))
        {
            await AssertOAuthErrorAsync(withoutNonce, "use_dpop_nonce");
            nonce = withoutNonce.Headers.GetValues("DPoP-Nonce").Single();
        }

        using (var wrongNonce = await PostTokenAsync(client, ClientCredentialsForm(scope), clientId, key.CreateProof("POST", TokenPath, nonce: "not-a-nonce")))
        {
            await AssertOAuthErrorAsync(wrongNonce, "use_dpop_nonce");
        }

        using var withNonce = await PostTokenAsync(client, ClientCredentialsForm(scope), clientId, key.CreateProof("POST", TokenPath, nonce: nonce));
        var tokens = await ReadJsonAsync(withNonce, HttpStatusCode.OK);

        Assert.Equal("DPoP", tokens.GetProperty("token_type").GetString());
        Assert.Equal(nonce, withNonce.Headers.GetValues("DPoP-Nonce").Single());

        // A resource asks for the nonce the same way, with a challenge.
        var userId = await factory.CreateUserAsync();
        var accessToken = await factory.IssueAccessTokenAsync(userId, ["openid"], jwkThumbprint: key.Thumbprint);

        using var userInfo = await SendWithProofAsync(client, HttpMethod.Get, "/oauth/userinfo", accessToken, key.CreateProof("GET", "/oauth/userinfo", accessToken));

        Assert.Equal(HttpStatusCode.Unauthorized, userInfo.StatusCode);
        Assert.StartsWith("DPoP error=\"use_dpop_nonce\"", userInfo.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
        Assert.Equal(nonce, userInfo.Headers.GetValues("DPoP-Nonce").Single());
    }

    [Fact]
    public async Task UserInfo_BoundTokenWithProof_ReturnsClaims()
    {
        using var key = DpopKey.Create();
        var userId = await factory.CreateUserAsync();
        var accessToken = await factory.IssueAccessTokenAsync(userId, ["openid"], jwkThumbprint: key.Thumbprint);

        using var response = await SendWithProofAsync(_client, HttpMethod.Get, "/oauth/userinfo", accessToken, key.CreateProof("GET", "/oauth/userinfo", accessToken));
        var claims = await ReadJsonAsync(response, HttpStatusCode.OK);

        Assert.Equal(userId.ToString(), claims.GetProperty("sub").GetString());
    }

    [Fact]
    public async Task UserInfo_BoundTokenAsBearer_IsRejected()
    {
        using var key = DpopKey.Create();
        var userId = await factory.CreateUserAsync();
        var accessToken = await factory.IssueAccessTokenAsync(userId, ["openid"], jwkThumbprint: key.Thumbprint);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/oauth/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Add("DPoP", key.CreateProof("GET", "/oauth/userinfo", accessToken));

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.StartsWith("Bearer error=\"invalid_token\"", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("no-proof", "invalid_dpop_proof")]
    [InlineData("other-key", "invalid_token")]
    [InlineData("wrong-ath", "invalid_dpop_proof")]
    [InlineData("no-ath", "invalid_dpop_proof")]
    [InlineData("wrong-path", "invalid_dpop_proof")]
    [InlineData("bearer-token", "invalid_token")]
    public async Task UserInfo_InvalidDpopRequest_IsRejected(string defect, string error)
    {
        using var key = DpopKey.Create();
        using var otherKey = DpopKey.Create();
        var userId = await factory.CreateUserAsync();
        var accessToken = await factory.IssueAccessTokenAsync(userId, ["openid"], jwkThumbprint: defect == "bearer-token" ? null : key.Thumbprint);

        string? proof = defect switch
        {
            "no-proof" => null,
            "other-key" => otherKey.CreateProof("GET", "/oauth/userinfo", accessToken),
            "wrong-ath" => key.CreateProof("GET", "/oauth/userinfo", "another-access-token"),
            "no-ath" => key.CreateProof("GET", "/oauth/userinfo"),
            "wrong-path" => key.CreateProof("GET", "/api/me", accessToken),
            _ => key.CreateProof("GET", "/oauth/userinfo", accessToken)
        };

        using var response = await SendWithProofAsync(_client, HttpMethod.Get, "/oauth/userinfo", accessToken, proof);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.StartsWith($"DPoP error=\"{error}\"", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UserInfo_WithoutToken_OffersBothSchemes()
    {
        using var response = await _client.GetAsync("/oauth/userinfo", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(["Bearer", ResourceAuthorization.DpopChallenge], response.Headers.WwwAuthenticate.Select(value => value.ToString()));
    }

    [Fact]
    public async Task AdminApi_BoundTokenWithProof_Succeeds()
    {
        using var key = DpopKey.Create();
        var userId = await factory.CreateUserAsync(PermissionNames.Users.Read);
        var accessToken = await factory.IssueAccessTokenAsync(userId, [AdminApiScope.Name], jwkThumbprint: key.Thumbprint);

        using var response = await SendWithProofAsync(_client, HttpMethod.Get, "/api/users", accessToken, key.CreateProof("GET", "/api/users", accessToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AdminApi_BoundTokenAsBearer_IsRejected()
    {
        using var key = DpopKey.Create();
        var userId = await factory.CreateUserAsync(PermissionNames.Users.Read);
        var accessToken = await factory.IssueAccessTokenAsync(userId, [AdminApiScope.Name], jwkThumbprint: key.Thumbprint);

        using var response = await SendAdminAsync(HttpMethod.Get, "/api/users", accessToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer error=\"invalid_token\"", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task AdminApi_ProofForAnotherPath_IsRejected()
    {
        using var key = DpopKey.Create();
        var userId = await factory.CreateUserAsync(PermissionNames.Users.Read);
        var accessToken = await factory.IssueAccessTokenAsync(userId, [AdminApiScope.Name], jwkThumbprint: key.Thumbprint);

        using var response = await SendWithProofAsync(_client, HttpMethod.Get, "/api/users", accessToken, key.CreateProof("GET", "/api/roles", accessToken));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.StartsWith("DPoP error=\"invalid_dpop_proof\"", response.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AdminApi_ReplayedProof_IsRejected()
    {
        using var key = DpopKey.Create();
        var userId = await factory.CreateUserAsync(PermissionNames.Users.Read);
        var accessToken = await factory.IssueAccessTokenAsync(userId, [AdminApiScope.Name], jwkThumbprint: key.Thumbprint);
        var proof = key.CreateProof("GET", "/api/users", accessToken);

        using (var first = await SendWithProofAsync(_client, HttpMethod.Get, "/api/users", accessToken, proof))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        using var replay = await SendWithProofAsync(_client, HttpMethod.Get, "/api/users", accessToken, proof);

        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.StartsWith("DPoP error=\"invalid_dpop_proof\"", replay.Headers.WwwAuthenticate.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task JwtAccessToken_ContainsTheKey()
    {
        using var key = DpopKey.Create();
        var scope = await CreateScopeAsync();
        var identifier = $"https://{Guid.NewGuid():N}.example.com/api";
        await CreateConfidentialClientAsync(GrantTypes.AuthorizationCode, [], [scope], client =>
        {
            client.SetResourceIdentifier(identifier, allowHttp: false);
            client.SetAccessTokenFormat(AccessTokenFormat.Jwt);
        });
        var (serviceId, _) = await CreateServiceAsync(scopeName: scope);

        var form = ClientCredentialsForm(scope);
        form.Add(new("resource", identifier));

        using var response = await PostTokenAsync(_client, form, serviceId, key.CreateProof("POST", TokenPath));
        var tokens = await ReadJsonAsync(response, HttpStatusCode.OK);
        var accessToken = tokens.GetProperty("access_token").GetString()!;

        var claims = JsonSerializer.Deserialize<JsonElement>(Base64Url.DecodeFromChars(accessToken.Split('.')[1]));

        // RFC 9449, Section 6.1: the API checks the proof against cnf.jkt offline.
        Assert.Equal(key.Thumbprint, claims.GetProperty("cnf").GetProperty("jkt").GetString());
        Assert.Equal("DPoP", tokens.GetProperty("token_type").GetString());
    }

    [Fact]
    public async Task Discovery_PublishesTheAlgorithms()
    {
        var document = await _client.GetFromJsonAsync<JsonElement>("/.well-known/openid-configuration", TestContext.Current.CancellationToken);

        Assert.Equal(
            ["ES256", "ES384", "RS256", "PS256"],
            document.GetProperty("dpop_signing_alg_values_supported").EnumerateArray().Select(value => value.GetString()));
    }

    private async Task<string> GetCodeAsync(Dictionary<string, string?> parameters)
    {
        var userId = await factory.CreateUserAsync();
        var sessionToken = await factory.CreateSessionAsync(userId);

        return await AuthorizationCodeFlow.GetCodeAsync(_client, parameters, sessionToken);
    }

    private async Task<string> GetPushedCodeAsync(Guid clientId, string redirectUri, string? proof)
    {
        using var push = await PushAsync(AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid"), proof);
        var pushed = await ReadJsonAsync(push, HttpStatusCode.Created);

        return await GetCodeAsync(new Dictionary<string, string?>
        {
            ["client_id"] = clientId.ToString(),
            ["request_uri"] = pushed.GetProperty("request_uri").GetString()
        });
    }

    private async Task<HttpResponseMessage> PushAsync(Dictionary<string, string?> parameters, string? proof)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/par")
        {
            Content = new FormUrlEncodedContent(parameters.Where(parameter => parameter.Value is not null)!)
        };

        if (proof is not null)
        {
            request.Headers.Add("DPoP", proof);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static List<KeyValuePair<string, string>> ClientCredentialsForm(string scope)
    {
        return [new("grant_type", "client_credentials"), new("scope", scope)];
    }

    private static List<KeyValuePair<string, string>> CodeForm(Guid clientId, string redirectUri, string code)
    {
        return
        [
            new("grant_type", "authorization_code"),
            new("client_id", clientId.ToString()),
            new("code", code),
            new("redirect_uri", redirectUri),
            new("code_verifier", AuthorizationCodeFlow.CodeVerifier)
        ];
    }

    private static List<KeyValuePair<string, string>> RefreshForm(Guid clientId, string refreshToken)
    {
        return
        [
            new("grant_type", "refresh_token"),
            new("client_id", clientId.ToString()),
            new("refresh_token", refreshToken)
        ];
    }

    private Task<HttpResponseMessage> RequestClientCredentialsAsync(Guid clientId, string scope, params string[] proofs)
    {
        return PostTokenAsync(_client, ClientCredentialsForm(scope), clientId, proofs);
    }

    private static async Task<HttpResponseMessage> PostTokenAsync(
        HttpClient client,
        IEnumerable<KeyValuePair<string, string>> form,
        Guid? basicClientId,
        params string[] proofs)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, TokenPath) { Content = new FormUrlEncodedContent(form) };

        if (basicClientId is { } id)
        {
            request.Headers.Authorization = BasicAuthorization(id);
        }

        foreach (var proof in proofs)
        {
            request.Headers.Add("DPoP", proof);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> SendWithProofAsync(HttpClient client, HttpMethod method, string path, string accessToken, string? proof)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("DPoP", accessToken);

        if (proof is not null)
        {
            request.Headers.Add("DPoP", proof);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<Guid> GetAdminUiClientIdAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.Clients
            .Where(client => client.RedirectUris.Any(uri => uri.Value == $"{AuthoraApiFactory.Issuer}/admin/callback"))
            .Select(client => client.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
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

    private async Task<JsonElement> IntrospectAsync(Guid callerId, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/oauth/introspect")
        {
            Content = new FormUrlEncodedContent([new("token", token)])
        };
        request.Headers.Authorization = BasicAuthorization(callerId);

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        return await ReadJsonAsync(response, HttpStatusCode.OK);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {body}");

        return JsonSerializer.Deserialize<JsonElement>(body);
    }

    private static async Task<(string Error, string Description)> AssertOAuthErrorAsync(HttpResponseMessage response, string error)
    {
        var body = await ReadJsonAsync(response, HttpStatusCode.BadRequest);

        Assert.Equal(error, body.GetProperty("error").GetString());

        return (error, body.GetProperty("error_description").GetString()!);
    }

    private async Task<string> CreateScopeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var name = $"dpop{Guid.NewGuid():N}.read";
        context.Scopes.Add(Scope.Create(name, "Read"));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return name;
    }

    private async Task<(Guid ClientId, string Scope)> CreateServiceAsync(Action<Client>? configure = null, string? scopeName = null)
    {
        var scope = scopeName ?? await CreateScopeAsync();
        var clientId = await CreateConfidentialClientAsync(GrantTypes.ClientCredentials, [scope], [], configure ?? (_ => { }));

        return (clientId, scope);
    }

    private async Task<(Guid ClientId, string RedirectUri)> CreateConfidentialWebClientAsync()
    {
        var redirectUri = $"https://{Guid.NewGuid():N}.example.com/callback";
        var clientId = await CreateConfidentialClientAsync(
            GrantTypes.AuthorizationCode | GrantTypes.RefreshToken,
            ["openid"],
            [],
            client => client.AddRedirectUri(redirectUri));

        return (clientId, redirectUri);
    }

    private async Task<Guid> CreateConfidentialClientAsync(
        GrantTypes grantTypes,
        string[] allowedScopes,
        string[] servedScopes,
        Action<Client> configure)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var secretHasher = scope.ServiceProvider.GetRequiredService<ISecretHasher>();

        var client = Client.Create("DPoP test", ClientType.Confidential);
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

    private async Task<List<string>> GetAuditTypesAsync(Guid clientId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.AuditEvents
            .Where(auditEvent => auditEvent.TargetId == clientId.ToString())
            .Select(auditEvent => auditEvent.Type)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     The types of the audit events recorded for requests of a Client, e.g. reuse events, whose target is the User.
    /// </summary>
    private async Task<List<string>> GetAuditTypesOfActorAsync(Guid clientId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.AuditEvents
            .Where(auditEvent => auditEvent.ActorClientId == clientId)
            .Select(auditEvent => auditEvent.Type)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private static AuthenticationHeaderValue BasicAuthorization(Guid clientId)
    {
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{Secret}")));
    }
}
