// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.SigningKeys;
using Authora.Core.Application.SigningKeys.Maintain;
using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Security;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the signing keys Authora manages itself: the first key, a next key that is published before it signs,
///     the promotion, the retirement and the removal on schedule, across two instances, and the rotation and
///     revocation through the admin API. Each test starts from an empty key set and runs the maintenance with the
///     points in time it needs, like the timer of every instance does.
/// </summary>
/// <param name="instances">Two instances with automatic keys.</param>
public sealed class AutomaticSigningKeyTests(AutomaticKeysInstances instances) : IClassFixture<AutomaticKeysInstances>
{
    private static readonly AutomaticKeysOptions Schedule = new();

    private readonly HttpClient _client = instances.First.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task FirstRun_OnBothInstancesAtOnce_CreatesOneActiveKey()
    {
        await DeleteKeysAsync();
        var now = Now();

        await Task.WhenAll(instances.All.Select(instance => GetService(instance).RunOnceAsync(now, TestContext.Current.CancellationToken)));
        await ReloadAsync(now);

        var key = Assert.Single(await GetKeysAsync());

        Assert.Equal(now, key.ActivatesAt);
        Assert.NotNull(key.ProtectedPrivateKey);
        Assert.All(instances.All, instance => Assert.Equal(key.KeyId, GetProvider(instance).SigningKey.KeyId));

        var events = await GetEventsAsync(key.KeyId);

        Assert.Single(events, auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Created);
        Assert.Single(events, auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Activated);
    }

    [Fact]
    public async Task Schedule_PublishesNextKeyFirst_ThenPromotesRetiresAndRemoves()
    {
        var start = await ResetAsync();
        var first = Assert.Single(await GetKeysAsync());
        var rotationDue = start + Schedule.RotationInterval;

        // Not yet within the lead.
        await RunAsync(rotationDue - Schedule.PublishLead - TimeSpan.FromMinutes(1));
        Assert.Single(await GetKeysAsync());

        // Within the lead: the next key is published for the whole lead, while the first one still signs.
        var publishedAt = rotationDue - Schedule.PublishLead + TimeSpan.FromMinutes(1);
        await RunAsync(publishedAt);

        var next = Assert.Single(await GetKeysAsync(), key => key.Id != first.Id);

        Assert.Equal(publishedAt + Schedule.PublishLead, next.ActivatesAt);
        Assert.All(instances.All, instance =>
        {
            var provider = GetProvider(instance);

            Assert.Equal(first.KeyId, provider.SigningKey.KeyId);
            Assert.Equal(first.KeyId, provider.PublishedKeys[0].KeyId);
            Assert.Contains(provider.PublishedKeys, key => key.KeyId == next.KeyId);
        });

        var jwks = await GetJwksKeyIdsAsync();

        Assert.Contains(first.KeyId, jwks);
        Assert.Contains(next.KeyId, jwks);
        Assert.Equal(3, jwks.Count); // With the key file of AdditionalKeyPaths.

        var idToken = SignIdToken(GetProvider(instances.First));

        // Until its activation, the first key signs.
        await RunAsync(next.ActivatesAt - TimeSpan.FromSeconds(1));
        Assert.All(instances.All, instance => Assert.Equal(first.KeyId, GetProvider(instance).SigningKey.KeyId));

        // Promotion: the next key signs, the first one retires but stays published.
        await RunAsync(next.ActivatesAt);

        Assert.All(instances.All, instance => Assert.Equal(next.KeyId, GetProvider(instance).SigningKey.KeyId));
        Assert.Equal(next.ActivatesAt, (await GetKeyAsync(first.Id)).RetiresAt);
        Assert.True(Verify(idToken, instances.Second));

        var events = await GetEventsAsync(first.KeyId, next.KeyId);

        Assert.Single(events, auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Created && auditEvent.TargetId == next.KeyId);
        Assert.Single(events, auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Activated && auditEvent.TargetId == next.KeyId);
        Assert.Single(events, auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Retired && auditEvent.TargetId == first.KeyId);

        // Still published until the retention has passed.
        await RunAsync(next.ActivatesAt + Schedule.RetainFor - TimeSpan.FromMinutes(1));
        Assert.True(Verify(idToken, instances.Second));

        await RunAsync(next.ActivatesAt + Schedule.RetainFor);

        var removed = await GetKeyAsync(first.Id);

        Assert.NotNull(removed.RemovedAt);
        Assert.Null(removed.ProtectedPrivateKey);
        Assert.Null(removed.RevokedAt);
        Assert.False(Verify(idToken, instances.Second));
        Assert.DoesNotContain(first.KeyId, await GetJwksKeyIdsAsync());
        Assert.Single(await GetEventsAsync(first.KeyId), auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Removed);
    }

    [Fact]
    public async Task IdToken_IsSignedWithActiveKey_AndValidatesAgainstJwks()
    {
        await ResetAsync();
        var active = Assert.Single(await GetKeysAsync());

        var userId = await instances.First.CreateUserAsync();
        var sessionToken = await instances.First.CreateSessionAsync(userId);
        var (clientId, redirectUri) = await instances.First.CreatePublicClientAsync("openid");

        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        var code = await AuthorizationCodeFlow.GetCodeAsync(_client, parameters, sessionToken);
        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_client, clientId, redirectUri, code);
        var (header, _) = await AuthorizationCodeFlow.VerifyIdTokenAsync(_client, tokens.GetProperty("id_token").GetString()!);

        Assert.Equal(active.KeyId, header.GetProperty("kid").GetString());
    }

    [Fact]
    public async Task Rotate_PublishesNextKeyThatSignsAfterTheLead_AndConflictsWhileOneWaits()
    {
        await ResetAsync();
        var active = Assert.Single(await GetKeysAsync());
        var token = await IssueTokenAsync(PermissionNames.SigningKeys.Read, PermissionNames.SigningKeys.Rotate);
        var before = DateTime.UtcNow;

        using var response = await SendAsync(HttpMethod.Post, "/api/signing-keys/rotate", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var activatesAt = created.GetProperty("activatesAt").GetDateTime();

        Assert.Equal("Next", created.GetProperty("state").GetString());
        Assert.InRange(activatesAt, before + Schedule.PublishLead - TimeSpan.FromSeconds(5), DateTime.UtcNow + Schedule.PublishLead);

        // Published on this instance at once, without signing.
        var provider = GetProvider(instances.First);

        Assert.Equal(active.KeyId, provider.SigningKey.KeyId);
        Assert.Contains(provider.PublishedKeys, key => key.KeyId == created.GetProperty("keyId").GetString());

        using (var again = await SendAsync(HttpMethod.Post, "/api/signing-keys/rotate", token))
        {
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        }

        using var list = await SendAsync(HttpMethod.Get, "/api/signing-keys", token);
        var body = await list.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var keys = body.GetProperty("keys").EnumerateArray().ToList();

        Assert.Equal("Automatic", body.GetProperty("keyManagement").GetString());
        Assert.Equal(["Next", "Active", "Published"], keys.Select(key => key.GetProperty("state").GetString()));
        Assert.Equal("File", keys[2].GetProperty("source").GetString());
        Assert.True((activatesAt - keys[1].GetProperty("retiresAt").GetDateTime()).Duration() < TimeSpan.FromMilliseconds(1));
        Assert.DoesNotContain("PrivateKey", await list.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.OrdinalIgnoreCase);

        var createdEvent = Assert.Single(
            await GetEventsAsync(created.GetProperty("keyId").GetString()!),
            auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Created);

        Assert.StartsWith($"Reason {SigningKeyChangeReason.Manual}", createdEvent.Details, StringComparison.Ordinal);
        Assert.NotNull(createdEvent.ActorUserId);
    }

    [Fact]
    public async Task RevokeActiveKey_WithNextKey_LetsTheNextKeySignAtOnce()
    {
        var start = await ResetAsync();
        var active = Assert.Single(await GetKeysAsync());

        // The scheduled next key, published long before it was due to sign.
        await RunAsync(start + Schedule.RotationInterval - Schedule.PublishLead + TimeSpan.FromMinutes(1));
        await ReloadAsync(DateTime.UtcNow);

        var next = Assert.Single(await GetKeysAsync(), key => key.Id != active.Id);
        var idToken = SignIdToken(GetProvider(instances.First));
        var token = await IssueTokenAsync(PermissionNames.SigningKeys.Rotate);

        using var response = await SendAsync(HttpMethod.Post, $"/api/signing-keys/{active.Id}/revoke", token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var revoked = await GetKeyAsync(active.Id);

        Assert.NotNull(revoked.RevokedAt);
        Assert.NotNull(revoked.RemovedAt);
        Assert.Null(revoked.ProtectedPrivateKey);
        Assert.True((await GetKeyAsync(next.Id)).ActivatesAt <= DateTime.UtcNow);

        // The instance that revoked it at once; the other one with its next load.
        Assert.Equal(next.KeyId, GetProvider(instances.First).SigningKey.KeyId);
        Assert.DoesNotContain(active.KeyId, await GetJwksKeyIdsAsync());
        Assert.False(Verify(idToken, instances.First));

        await GetProvider(instances.Second).ReloadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(next.KeyId, GetProvider(instances.Second).SigningKey.KeyId);

        var events = await GetEventsAsync(active.KeyId, next.KeyId);

        Assert.Single(events, auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Revoked && auditEvent.TargetId == active.KeyId);
        Assert.Single(events, auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Activated && auditEvent.TargetId == next.KeyId);
    }

    [Fact]
    public async Task RevokeActiveKey_WithoutNextKey_CreatesNewActiveKey()
    {
        await ResetAsync();
        var active = Assert.Single(await GetKeysAsync());
        var token = await IssueTokenAsync(PermissionNames.SigningKeys.Rotate);

        using (var response = await SendAsync(HttpMethod.Post, $"/api/signing-keys/{active.Id}/revoke", token))
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }

        var replacement = Assert.Single(await GetKeysAsync(), key => key.RemovedAt is null);

        Assert.Equal(replacement.KeyId, GetProvider(instances.First).SigningKey.KeyId);

        // A removed key cannot be revoked again.
        using (var again = await SendAsync(HttpMethod.Post, $"/api/signing-keys/{active.Id}/revoke", token))
        {
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        }

        using (var unknown = await SendAsync(HttpMethod.Post, $"/api/signing-keys/{Guid.NewGuid()}/revoke", token))
        {
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        }
    }

    [Fact]
    public async Task Endpoints_WithoutPermission_AreForbidden()
    {
        var readOnly = await IssueTokenAsync(PermissionNames.SigningKeys.Read);
        var none = await IssueTokenAsync(PermissionNames.Users.Read);

        using var rotate = await SendAsync(HttpMethod.Post, "/api/signing-keys/rotate", readOnly);
        using var revoke = await SendAsync(HttpMethod.Post, $"/api/signing-keys/{Guid.NewGuid()}/revoke", readOnly);
        using var list = await SendAsync(HttpMethod.Get, "/api/signing-keys", none);

        Assert.Equal(HttpStatusCode.Forbidden, rotate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
    }

    [Fact]
    public async Task ActiveKeyThatCannotBeDecrypted_IsReportedAndReplaced()
    {
        await DeleteKeysAsync();
        var now = Now();
        var created = now - MaintainSigningKeysService.RecoveryDelay - TimeSpan.FromMinutes(1);

        // A key whose private part was encrypted with Data Protection keys that are lost.
        using var rsa = RSA.Create(2048);
        var unreadable = ManagedSigningKey.Create(
            SigningKey.ComputeKeyId(rsa.ExportParameters(includePrivateParameters: false)),
            SigningKey.Algorithm,
            rsa.ExportSubjectPublicKeyInfo(),
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)),
            created,
            created);

        await using (var scope = instances.First.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
            context.SigningKeys.Add(unreadable);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await ReloadAsync(now);

        Assert.Throws<InvalidOperationException>(() => GetProvider(instances.First).SigningKey);
        Assert.Contains(GetProvider(instances.First).PublishedKeys, key => key.KeyId == unreadable.KeyId);
        Assert.Equal(HealthStatus.Unhealthy, await CheckHealthAsync());

        await RunAsync(now);

        var replacement = Assert.Single(await GetKeysAsync(), key => key.Id != unreadable.Id);

        Assert.Equal(replacement.KeyId, GetProvider(instances.First).SigningKey.KeyId);
        Assert.Equal(now, (await GetKeyAsync(unreadable.Id)).RetiresAt);
        Assert.Equal(HealthStatus.Healthy, await CheckHealthAsync());
        Assert.Contains(
            await GetEventsAsync(replacement.KeyId),
            auditEvent => auditEvent.Type == AuditEventTypes.SigningKeys.Created && auditEvent.Details!.StartsWith($"Reason {SigningKeyChangeReason.Recovery}", StringComparison.Ordinal));
    }

    [Fact]
    public async Task HealthCheck_IsDegradedWhileTheRotationIsStuck()
    {
        await ResetAsync();

        // The health check uses the real clock, so the key it sees must be due within the lead from now.
        await using (var scope = instances.First.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

            // Due within the lead for longer than the two runs of grace (the tests run every hour).
            var activatesAt = DateTime.UtcNow - Schedule.RotationInterval + Schedule.PublishLead - TimeSpan.FromHours(3);

            await context.Database.ExecuteSqlAsync(
                $"UPDATE auth.signing_keys SET \"CreatedAt\" = {activatesAt}, \"ActivatesAt\" = {activatesAt}",
                TestContext.Current.CancellationToken);
        }

        await ReloadAsync(DateTime.UtcNow);

        Assert.Equal(HealthStatus.Degraded, await CheckHealthAsync());

        await RunAsync(DateTime.UtcNow);

        Assert.Equal(HealthStatus.Healthy, await CheckHealthAsync());
    }

    [Fact]
    public async Task HealthCheck_IsDegradedWhileAKeyFileCannotBeLoaded_AndThePreviousFileKeyStaysPublished()
    {
        await ResetAsync();
        var path = instances.First.PreviousKeyPath;
        var content = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        var fileKeyId = GetProvider(instances.First).PublishedKeys[^1].KeyId;

        Assert.Equal(HealthStatus.Healthy, await CheckHealthAsync());

        try
        {
            await File.WriteAllTextAsync(path, "not a key", TestContext.Current.CancellationToken);
            await GetProvider(instances.First).ReloadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HealthStatus.Degraded, await CheckHealthAsync());
            Assert.Contains(fileKeyId, await GetJwksKeyIdsAsync());

            // Still reported by the next load, although nothing changed.
            await GetProvider(instances.First).ReloadAsync(TestContext.Current.CancellationToken);
            Assert.Equal(HealthStatus.Degraded, await CheckHealthAsync());
        }
        finally
        {
            await File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);
        }

        await GetProvider(instances.First).ReloadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HealthStatus.Healthy, await CheckHealthAsync());
        Assert.Contains(fileKeyId, await GetJwksKeyIdsAsync());
    }

    // PostgreSQL stores microseconds, so points in time are compared at whole seconds.
    private static DateTime Now()
    {
        var now = DateTime.UtcNow;
        return new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
    }

    private static DatabaseSigningKeyProvider GetProvider(AuthoraApiFactory instance)
    {
        return instance.Services.GetRequiredService<DatabaseSigningKeyProvider>();
    }

    private static AutomaticSigningKeyService GetService(AuthoraApiFactory instance)
    {
        return instance.Services.GetServices<IHostedService>().OfType<AutomaticSigningKeyService>().Single();
    }

    // A JWS like an ID Token, signed with the key that signs at the moment.
    private static string SignIdToken(DatabaseSigningKeyProvider provider)
    {
        var key = provider.SigningKey;
        var header = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { alg = SigningKey.Algorithm, kid = key.KeyId, typ = "JWT" }));
        var payload = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { iss = AuthoraApiFactory.Issuer, sub = Guid.NewGuid() }));

        return $"{header}.{payload}.{Base64Url.EncodeToString(key.Sign(Encoding.ASCII.GetBytes($"{header}.{payload}")))}";
    }

    // Verifies a token with the published key its header names, like a Client with the JWKS of the instance.
    private static bool Verify(string token, AuthoraApiFactory instance)
    {
        var parts = token.Split('.');
        using var header = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
        var kid = header.RootElement.GetProperty("kid").GetString();
        var key = GetProvider(instance).PublishedKeys.FirstOrDefault(candidate => candidate.KeyId == kid);

        return key is not null && key.Verify(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Base64Url.DecodeFromChars(parts[2]));
    }

    private async Task DeleteKeysAsync()
    {
        await using var scope = instances.First.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        await context.SigningKeys.ExecuteDeleteAsync(TestContext.Current.CancellationToken);
    }

    // Starts from an empty key set: the first run creates the active key.
    private async Task<DateTime> ResetAsync()
    {
        await DeleteKeysAsync();

        var now = Now();
        await RunAsync(now);

        return now;
    }

    // Runs the maintenance on both instances, one after the other, then loads the keys on both, so each sees the
    // changes of the other.
    private async Task RunAsync(DateTime now)
    {
        foreach (var instance in instances.All)
        {
            await GetService(instance).RunOnceAsync(now, TestContext.Current.CancellationToken);
        }

        await ReloadAsync(now);
    }

    private async Task ReloadAsync(DateTime now)
    {
        foreach (var instance in instances.All)
        {
            await GetProvider(instance).ReloadAsync(now, TestContext.Current.CancellationToken);
        }
    }

    private async Task<List<ManagedSigningKey>> GetKeysAsync()
    {
        await using var scope = instances.First.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.SigningKeys.AsNoTracking().OrderBy(key => key.CreatedAt).ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<ManagedSigningKey> GetKeyAsync(Guid id)
    {
        return Assert.Single(await GetKeysAsync(), key => key.Id == id);
    }

    private async Task<List<AuditEvent>> GetEventsAsync(params string[] keyIds)
    {
        await using var scope = instances.First.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.AuditEvents.AsNoTracking()
            .Where(auditEvent => auditEvent.TargetType == AuditTargetTypes.SigningKey && keyIds.Contains(auditEvent.TargetId!))
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> GetJwksKeyIdsAsync()
    {
        var jwks = await _client.GetFromJsonAsync<JsonElement>("/.well-known/jwks.json", TestContext.Current.CancellationToken);

        return [.. jwks.GetProperty("keys").EnumerateArray().Select(key => key.GetProperty("kid").GetString()!)];
    }

    private async Task<HealthStatus> CheckHealthAsync()
    {
        var report = await instances.First.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(registration => registration.Name == "signing-keys", TestContext.Current.CancellationToken);

        return report.Status;
    }

    private async Task<string> IssueTokenAsync(params string[] permissions)
    {
        var userId = await instances.First.CreateUserAsync(permissions);

        return await instances.First.IssueAccessTokenAsync(userId, [AdminApiScope.Name]);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
