// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using Authora.Api.Authentication;
using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Audit.Verify;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Auditing;
using Authora.Infrastructure.Cleanup;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Security;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks that several instances against one database work as one: requests of one browser and one Client can go
///     to any instance, startup seeds and records once, and the background work that must run once (cleanup, sealing
///     of the audit log, back-channel logout) does so when both instances run it at the same time.
/// </summary>
/// <param name="instances">Two instances of the Api.</param>
public sealed class MultipleInstancesTests(AuthoraInstances instances) : IClassFixture<AuthoraInstances>
{
    private const string Password = "correct horse battery staple";

    // Cookies are sent explicitly, so each request can go to another instance.
    private readonly HttpClient _first = CreateClient(instances.First);

    private readonly HttpClient _second = CreateClient(instances.Second);

    [Fact]
    public async Task ConcurrentStartup_SeedsOnceAndRecordsSystemEventsOnce()
    {
        // Each instance checks its signing keys at startup; these calls make sure both have, under the same lock.
        await Task.WhenAll(instances.All.Select(instance => GetSigningKeyReloadService(instance).RecordIfChangedAsync(TestContext.Current.CancellationToken)));

        await using var scope = instances.First.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        Assert.Equal(PermissionNames.All.Count, await context.Permissions.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await context.Roles.CountAsync(role => role.Name == Role.AdministratorName, TestContext.Current.CancellationToken));

        string[] once = [AuditEventTypes.System.ClientBootstrapped, AuditEventTypes.System.AdministratorBootstrapped, AuditEventTypes.System.SigningKeysChanged];

        var systemEvents = await context.AuditEvents.AsNoTracking()
            .Where(auditEvent => once.Contains(auditEvent.Type))
            .Select(auditEvent => new { auditEvent.Type, auditEvent.TargetId, auditEvent.Details })
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Contains(systemEvents, auditEvent => auditEvent.Type == AuditEventTypes.System.ClientBootstrapped);
        Assert.Contains(systemEvents, auditEvent => auditEvent.Type == AuditEventTypes.System.SigningKeysChanged);
        Assert.All(systemEvents.GroupBy(auditEvent => auditEvent), group => Assert.Single(group));
    }

    [Fact]
    public async Task SigningKeyChange_SeenByBothInstances_IsRecordedOnce()
    {
        using (var key = RSA.Create(2048))
        {
            await File.WriteAllTextAsync(instances.First.SigningKeyPath, key.ExportPkcs8PrivateKeyPem(), TestContext.Current.CancellationToken);
        }

        foreach (var instance in instances.All)
        {
            instance.Services.GetRequiredService<PemSigningKeyProvider>().Reload();
        }

        var keyIds = instances.All.Select(instance => instance.Services.GetRequiredService<PemSigningKeyProvider>().SigningKey.KeyId).Distinct();
        var keyId = Assert.Single(keyIds);

        await Task.WhenAll(instances.All.Select(instance => GetSigningKeyReloadService(instance).RecordIfChangedAsync(TestContext.Current.CancellationToken)));

        await using var scope = instances.First.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        Assert.Equal(1, await context.AuditEvents.CountAsync(
            auditEvent => auditEvent.Type == AuditEventTypes.System.SigningKeysChanged && auditEvent.TargetId == keyId,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AuthorizationCodeFlow_AlternatingInstances_WorksAndNotifiesOnce()
    {
        var (_, email) = await instances.First.CreateUserWithPasswordAsync(Password);
        var (clientId, redirectUri) = await instances.First.CreatePublicClientAsync("openid");
        var logoutUri = await SetBackchannelLogoutUriAsync(clientId, redirectUri);

        // Sign-in: the form from the first instance, posted to the second, so the antiforgery token crosses instances.
        var sessionToken = await SignInAsync(email);

        // Consent: the screen from the second instance, the decision posted to the first.
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        string antiforgeryToken;
        string antiforgeryCookie;

        using (var consent = await AuthorizationCodeFlow.GetAsync(_second, parameters, sessionToken))
        {
            Assert.Equal(HttpStatusCode.OK, consent.StatusCode);

            (antiforgeryToken, antiforgeryCookie) = await AuthorizationCodeFlow.ReadAntiforgeryAsync(consent);
        }

        string code;

        using (var decision = new HttpRequestMessage(HttpMethod.Post, "/oauth/authorize"))
        {
            decision.Content = new FormUrlEncodedContent(parameters
                .Where(parameter => parameter.Value is not null)
                .Append(new("decision", "allow"))
                .Append(new("__RequestVerificationToken", antiforgeryToken))!);
            decision.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}; {antiforgeryCookie}");

            using var response = await _first.SendAsync(decision, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
            code = QueryHelpers.ParseQuery(response.Headers.Location!.Query)["code"].Single()!;
        }

        // Token from the second instance, verified with the keys the first one publishes.
        var tokens = await AuthorizationCodeFlow.ExchangeAsync(_second, clientId, redirectUri, code);
        var idToken = tokens.GetProperty("id_token").GetString()!;
        await AuthorizationCodeFlow.VerifyIdTokenAsync(_first, idToken);

        // Refresh at the first instance, and use the new Access Token at the second.
        JsonElement refreshed;

        using (var refresh = await _first.PostAsync(
            "/oauth/token",
            new FormUrlEncodedContent(
            [
                new("grant_type", "refresh_token"),
                new("client_id", clientId.ToString()),
                new("refresh_token", tokens.GetProperty("refresh_token").GetString()!)
            ]),
            TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

            refreshed = await refresh.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        }

        using (var userInfo = new HttpRequestMessage(HttpMethod.Get, "/oauth/userinfo"))
        {
            userInfo.Headers.Authorization = new AuthenticationHeaderValue("Bearer", refreshed.GetProperty("access_token").GetString());

            using var response = await _second.SendAsync(userInfo, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // Sign-out at the second instance queues one back-channel logout notification.
        using (var logout = new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString("/oauth/logout", "id_token_hint", idToken)))
        {
            logout.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}");

            using var response = await _second.SendAsync(logout, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        // Both instances deliver at the same time, twice: the notification is claimed and sent once.
        for (var round = 0; round < 2; round++)
        {
            await Task.WhenAll(instances.All.Select(instance => instance.DeliverBackchannelLogoutsAsync()));
        }

        Assert.Equal(1, instances.All.Sum(instance => instance.BackchannelLogoutHandler.ReceivedFor(logoutUri).Count));
    }

    [Fact]
    public async Task Cleanup_RunsOnOneInstanceAtATime()
    {
        var userId = await instances.First.CreateUserAsync();
        await instances.First.CreateSessionAsync(userId, signedInAt: DateTime.UtcNow - TimeSpan.FromDays(30));

        // While another instance holds the lock, a run is skipped and deletes nothing.
        await using (var scope = instances.First.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
            await context.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);

            var acquired = await context.Database
                .SqlQuery<bool>($"SELECT pg_try_advisory_lock({AdvisoryLockKeys.Cleanup}) AS \"Value\"")
                .SingleAsync(TestContext.Current.CancellationToken);
            Assert.True(acquired);

            try
            {
                Assert.False(await CleanAsync(instances.Second));
                Assert.True(await HasSessionAsync(userId));
            }
            finally
            {
                await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({AdvisoryLockKeys.Cleanup})", CancellationToken.None);
            }
        }

        // Both at the same time: at least one cleans up, neither fails.
        var results = await Task.WhenAll(instances.All.Select(CleanAsync));

        Assert.Contains(true, results);
        Assert.False(await HasSessionAsync(userId));

        // The lock is released after a run.
        Assert.True(await CleanAsync(instances.Second));
    }

    [Fact]
    public async Task AuditChain_SealedByBothInstancesAtOnce_IsOneIntactChain()
    {
        var eventIds = new List<Guid>();

        // Events from both instances, sealed by both in overlapping runs.
        for (var index = 0; index < 40; index++)
        {
            var instance = instances.All[index % 2];

            await using var scope = instance.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAuditLog>().RecordNowAsync(
                new AuditEntry(AuditEventTypes.Groups.Created, AuditTargetTypes.Group, Guid.NewGuid().ToString(), $"multi-instance {index}"),
                TestContext.Current.CancellationToken);
        }

        await Task.WhenAll(Enumerable.Range(0, 6).Select(index => SealAsync(instances.All[index % 2])));

        await using (var scope = instances.First.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

            eventIds.AddRange(await context.AuditEvents
                .Where(auditEvent => auditEvent.Type == AuditEventTypes.Groups.Created && auditEvent.Details!.StartsWith("multi-instance "))
                .Select(auditEvent => auditEvent.Id)
                .ToListAsync(TestContext.Current.CancellationToken));

            var links = await context.AuditChainLinks.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);

            // Every event sealed exactly once, and no gaps or forks in the Sequence.
            Assert.Equal(40, eventIds.Count);
            Assert.All(eventIds, eventId => Assert.Single(links, link => link.EventId == eventId));
            Assert.Equal(links.Count, links.Select(link => link.EventId).Distinct().Count());
            Assert.Equal(links.Max(link => link.Sequence) - links.Min(link => link.Sequence) + 1, links.Count);
        }

        var verifierId = await instances.First.CreateUserAsync(PermissionNames.Audit.Verify);
        var token = await instances.First.IssueAccessTokenAsync(verifierId, [AdminApiScope.Name]);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/audit-events/verification");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _second.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = (await response.Content.ReadFromJsonAsync<AuditChainVerificationResponse>(TestContext.Current.CancellationToken))!;

        Assert.True(result.IsIntact, result.Problem);
    }

    private static HttpClient CreateClient(AuthoraApiFactory instance)
    {
        return instance.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });
    }

    private static SigningKeyReloadService GetSigningKeyReloadService(AuthoraApiFactory instance)
    {
        return instance.Services.GetServices<IHostedService>().OfType<SigningKeyReloadService>().Single();
    }

    private static async Task<bool> CleanAsync(AuthoraApiFactory instance)
    {
        await using var scope = instance.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<ExpiredDataCleaner>()
            .CleanAsync(DateTime.UtcNow, TestContext.Current.CancellationToken);
    }

    private static async Task SealAsync(AuthoraApiFactory instance)
    {
        await using var scope = instance.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<AuditChainSealer>().SealAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> SignInAsync(string email)
    {
        string antiforgeryToken;
        string antiforgeryCookie;

        using (var page = await _first.GetAsync(SessionAuthenticationHandler.SignInPath, TestContext.Current.CancellationToken))
        {
            (antiforgeryToken, antiforgeryCookie) = await AuthorizationCodeFlow.ReadAntiforgeryAsync(page);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, SessionAuthenticationHandler.SignInPath)
        {
            Content = new FormUrlEncodedContent(
            [
                new("Email", email),
                new("Password", Password),
                new("__RequestVerificationToken", antiforgeryToken)
            ])
        };
        request.Headers.Add("Cookie", antiforgeryCookie);

        using var response = await _second.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var cookie = response.Headers.GetValues("Set-Cookie")
            .Single(cookie => cookie.StartsWith($"{SessionCookie.Name}=", StringComparison.Ordinal));

        return cookie[(SessionCookie.Name.Length + 1)..cookie.IndexOf(';', StringComparison.Ordinal)];
    }

    private async Task<string> SetBackchannelLogoutUriAsync(Guid clientId, string redirectUri)
    {
        var logoutUri = redirectUri.Replace("/callback", "/backchannel-logout", StringComparison.Ordinal);

        await using var scope = instances.First.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var client = await context.Clients.SingleAsync(client => client.Id == clientId, TestContext.Current.CancellationToken);

        client.SetBackchannelLogoutUri(logoutUri, allowHttp: false);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return logoutUri;
    }

    private async Task<bool> HasSessionAsync(Guid userId)
    {
        await using var scope = instances.Second.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.Sessions.AnyAsync(session => session.UserId == userId, TestContext.Current.CancellationToken);
    }
}
