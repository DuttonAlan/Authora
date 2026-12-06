// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Webhooks;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Persistence;
using Authora.Infrastructure.Webhooks;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the webhooks that receive audit events: the signed delivery, the filters, retries, the disabling, the rotation
///     of secrets, the Permissions, and that deliveries are audited only once, for the change of the webhook.
/// </summary>
/// <remarks>
///     The tests share one database and run one after another. Every test uses its own webhook URL and event types, so
///     the messages of one test never count for another.
/// </remarks>
public sealed class WebhookTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task Create_ReturnsTheSecretOnce_AndNeverReturnsItAgain()
    {
        var token = await CreateAdminTokenAsync();

        var created = await CreateWebhookAsync(token, $"https://siem.test/{Guid.NewGuid():N}");

        Assert.StartsWith("whsec_", created.Secret, StringComparison.Ordinal);

        using var response = await SendAsync(HttpMethod.Get, $"/api/webhooks/{created.Id}", token);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("whsec_", body, StringComparison.Ordinal);
        Assert.False(JsonDocument.Parse(body).RootElement.TryGetProperty("secret", out _));
    }

    [Fact]
    public async Task Create_WithPlainHttpUrl_IsRejected()
    {
        var token = await CreateAdminTokenAsync();

        using var response = await SendAsync(HttpMethod.Post, "/api/webhooks", token, new
        {
            name = "Plain",
            url = $"http://siem.test/{Guid.NewGuid():N}",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_IsAudited_WithTheWebhookAsTarget()
    {
        var token = await CreateAdminTokenAsync();
        var created = await CreateWebhookAsync(token, $"https://siem.test/{Guid.NewGuid():N}");

        using var response = await SendAsync(HttpMethod.Get, $"/api/audit-events?type=webhook.created&targetId={created.Id}", token);
        var search = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        Assert.Equal(1, search.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Delivery_SendsASignedMessage_ToAMatchingWebhook_Only()
    {
        var token = await CreateAdminTokenAsync();
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var created = await CreateWebhookAsync(token, url, eventTypes: ["user.*"]);

        var matching = $"user.matching-{Guid.NewGuid():N}";
        await RecordAsync(matching);
        await RecordAsync($"other.event-{Guid.NewGuid():N}");

        await factory.DeliverWebhooksAsync();

        var messages = factory.WebhookReceiver.ReceivedFor(url);
        var message = Assert.Single(messages);
        var body = JsonDocument.Parse(message.Body).RootElement;

        Assert.Equal("application/json", message.MediaType);
        Assert.Equal(body.GetProperty("id").GetString(), message.Id);
        Assert.Equal(matching, body.GetProperty("type").GetString());
        Assert.Equal(matching, body.GetProperty("data").GetProperty("type").GetString());
        Assert.Equal("test", body.GetProperty("data").GetProperty("details").GetString());
        AssertSignature(message, created.Secret);
    }

    [Fact]
    public async Task Delivery_RespectsTheOutcomeFilter()
    {
        var token = await CreateAdminTokenAsync();
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        await CreateWebhookAsync(token, url, outcome: "Failed");

        await RecordAsync($"outcome.succeeded-{Guid.NewGuid():N}", AuditOutcome.Succeeded);
        var failed = $"outcome.failed-{Guid.NewGuid():N}";
        await RecordAsync(failed, AuditOutcome.Failed);

        await factory.DeliverWebhooksAsync();

        var message = Assert.Single(factory.WebhookReceiver.ReceivedFor(url));
        Assert.Equal(failed, JsonDocument.Parse(message.Body).RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Delivery_DoesNotSendEventsThatOccurredBeforeTheWebhookExisted()
    {
        var token = await CreateAdminTokenAsync();
        var type = $"before.webhook-{Guid.NewGuid():N}";
        await RecordAsync(type);

        var url = $"https://siem.test/{Guid.NewGuid():N}";
        await CreateWebhookAsync(token, url, eventTypes: ["before.*"]);

        await factory.DeliverWebhooksAsync();

        Assert.Empty(factory.WebhookReceiver.ReceivedFor(url));
    }

    [Fact]
    public async Task Delivery_RetriesAFailedAttempt_ThenDelivers()
    {
        var token = await CreateAdminTokenAsync();
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var created = await CreateWebhookAsync(token, url, eventTypes: ["retry.*"]);

        factory.WebhookReceiver.Respond(url, HttpStatusCode.ServiceUnavailable);
        await RecordAsync($"retry.event-{Guid.NewGuid():N}");

        var now = DateTime.UtcNow;
        await factory.DeliverWebhooksAsync();

        var pending = Assert.Single(await GetDeliveriesAsync(token, created.Id));
        Assert.Equal("Pending", pending.GetProperty("status").GetString());
        Assert.Equal(1, pending.GetProperty("attempts").GetInt32());
        Assert.Equal(503, pending.GetProperty("lastStatusCode").GetInt32());
        Assert.True(pending.GetProperty("nextAttemptAt").GetDateTime() > now);

        factory.WebhookReceiver.Respond(url, HttpStatusCode.OK);
        await factory.DeliverWebhooksAsync(now.AddHours(1));

        var delivered = Assert.Single(await GetDeliveriesAsync(token, created.Id));
        Assert.Equal("Delivered", delivered.GetProperty("status").GetString());
        Assert.Equal(2, factory.WebhookReceiver.ReceivedFor(url).Count);
    }

    [Fact]
    public async Task Gone_DisablesTheWebhook_AndGivesUpTheDelivery()
    {
        var token = await CreateAdminTokenAsync();
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var created = await CreateWebhookAsync(token, url, eventTypes: ["gone.*"]);

        factory.WebhookReceiver.Respond(url, HttpStatusCode.Gone);
        await RecordAsync($"gone.event-{Guid.NewGuid():N}");

        await factory.DeliverWebhooksAsync();

        var webhook = await GetWebhookAsync(token, created.Id);

        Assert.False(webhook.GetProperty("isEnabled").GetBoolean());
        Assert.Equal("Gone", webhook.GetProperty("disabledReason").GetString());
        Assert.Equal("GivenUp", Assert.Single(await GetDeliveriesAsync(token, created.Id)).GetProperty("status").GetString());
        Assert.Single(factory.WebhookReceiver.ReceivedFor(url));
    }

    [Fact]
    public async Task Gone_ForSeveralDeliveries_DisablesTheWebhookOnce()
    {
        var token = await CreateAdminTokenAsync();
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var created = await CreateWebhookAsync(token, url, eventTypes: ["gone-batch.*"]);

        factory.WebhookReceiver.Respond(url, HttpStatusCode.Gone);
        await RecordAsync("gone-batch.first");
        await RecordAsync("gone-batch.second");
        await RecordAsync("gone-batch.third");

        await factory.DeliverWebhooksAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var webhookId = created.Id.ToString();

        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents.CountAsync(
            auditEvent => auditEvent.Type == AuditEventTypes.Webhooks.Disabled && auditEvent.TargetId == webhookId,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task WebhookDeletedDuringDelivery_StillRecordsTheOtherDeliveries()
    {
        var token = await CreateAdminTokenAsync();
        var deleted = await CreateWebhookAsync(token, $"https://siem.test/{Guid.NewGuid():N}", eventTypes: ["deleted-during.*"]);
        var kept = await CreateWebhookAsync(token, $"https://siem.test/{Guid.NewGuid():N}", eventTypes: ["deleted-during.*"]);

        await factory.DeliverWebhooksAsync();
        await RecordAsync("deleted-during.event");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<WebhookFanOut>().FanOutDueAsync(TestContext.Current.CancellationToken);

            var sender = new DeletingWebhookSender(factory.Services, deleted.Id);
            var deliverer = ActivatorUtilities.CreateInstance<WebhookDeliverer>(scope.ServiceProvider, sender);

            await deliverer.DeliverDueAsync(DateTime.UtcNow, TestContext.Current.CancellationToken);

            // Not the number of deliveries: webhooks of other tests that receive every event get this one too.
            Assert.Contains(deleted.Id, sender.SentTo);
            Assert.Contains(kept.Id, sender.SentTo);
        }

        Assert.Equal("Delivered", Assert.Single(await GetDeliveriesAsync(token, kept.Id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task TooManyGivenUpDeliveries_DisableTheWebhook()
    {
        var token = await CreateAdminTokenAsync();
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var created = await CreateWebhookAsync(token, url, eventTypes: ["flood.*"]);

        factory.WebhookReceiver.Respond(url, HttpStatusCode.InternalServerError);

        // Fifty events, each given up because it is older than a day when the run happens two days from now.
        for (var i = 0; i < 50; i++)
        {
            await RecordAsync($"flood.event-{i}");
        }

        await factory.DeliverWebhooksAsync(DateTime.UtcNow.AddDays(2));

        var webhook = await GetWebhookAsync(token, created.Id);

        Assert.False(webhook.GetProperty("isEnabled").GetBoolean());
        Assert.Equal("TooManyFailures", webhook.GetProperty("disabledReason").GetString());

        using var response = await SendAsync(HttpMethod.Get, $"/api/audit-events?type=webhook.disabled&targetId={created.Id}", token);
        var search = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        Assert.Equal(1, search.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task RotatedSecret_SignsWithBothSecrets_UntilThePreviousOneExpires()
    {
        var token = await CreateAdminTokenAsync();
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var created = await CreateWebhookAsync(token, url, eventTypes: ["rotated.*"]);

        using var rotation = await SendAsync(HttpMethod.Post, $"/api/webhooks/{created.Id}/rotate-secret", token);
        var rotated = JsonDocument.Parse(await rotation.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        var newSecret = rotated.GetProperty("secret").GetString()!;

        Assert.NotEqual(created.Secret, newSecret);

        await RecordAsync($"rotated.event-{Guid.NewGuid():N}");
        await factory.DeliverWebhooksAsync();

        var message = Assert.Single(factory.WebhookReceiver.ReceivedFor(url));

        Assert.Equal(2, message.Signature!.Split(' ').Length);
        AssertSignature(message, created.Secret);
        AssertSignature(message, newSecret);
    }

    [Fact]
    public async Task Test_SendsATestEvent_AndReportsTheStatusCode_WithoutChangingTheWebhook()
    {
        var token = await CreateAdminTokenAsync();
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var created = await CreateWebhookAsync(token, url);

        factory.WebhookReceiver.Respond(url, HttpStatusCode.InternalServerError);

        using var failed = await SendAsync(HttpMethod.Post, $"/api/webhooks/{created.Id}/test", token);
        var failedResult = JsonDocument.Parse(await failed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        Assert.False(failedResult.GetProperty("accepted").GetBoolean());
        Assert.Equal(500, failedResult.GetProperty("statusCode").GetInt32());

        factory.WebhookReceiver.Respond(url, HttpStatusCode.OK);

        using var accepted = await SendAsync(HttpMethod.Post, $"/api/webhooks/{created.Id}/test", token);
        var acceptedResult = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        Assert.True(acceptedResult.GetProperty("accepted").GetBoolean());

        var message = factory.WebhookReceiver.ReceivedFor(url).Last();

        Assert.Equal("webhook.test", JsonDocument.Parse(message.Body).RootElement.GetProperty("type").GetString());
        AssertSignature(message, created.Secret);
        Assert.Empty(await GetDeliveriesAsync(token, created.Id));
    }

    [Fact]
    public async Task Delete_RemovesTheWebhookAndItsDeliveries()
    {
        var token = await CreateAdminTokenAsync();
        var created = await CreateWebhookAsync(token, $"https://siem.test/{Guid.NewGuid():N}");

        await RecordAsync($"deleted.event-{Guid.NewGuid():N}");
        await factory.DeliverWebhooksAsync();

        using var deleted = await SendAsync(HttpMethod.Delete, $"/api/webhooks/{created.Id}", token);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var missing = await SendAsync(HttpMethod.Get, $"/api/webhooks/{created.Id}", token);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        Assert.False(await context.WebhookDeliveries.AnyAsync(delivery => delivery.WebhookId == created.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Manage_NeedsTheManagePermission_NotOnlyReadAccess()
    {
        var token = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.Webhooks.Read), [AdminApiScope.Name]);

        using var list = await SendAsync(HttpMethod.Get, "/api/webhooks", token);
        using var create = await SendAsync(HttpMethod.Post, "/api/webhooks", token, new
        {
            name = "Read only",
            url = $"https://siem.test/{Guid.NewGuid():N}",
        });

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Theory]
    [InlineData(PermissionNames.Webhooks.Manage)]
    [InlineData(PermissionNames.Clients.ManageFirstParty)]
    public async Task GrantingAnAdministratorOnlyPermission_IsOnlyAllowedForAdministrators(string permission)
    {
        var token = await factory.IssueAccessTokenAsync(
            await factory.CreateUserAsync(PermissionNames.Roles.GrantPermissions, permission),
            [AdminApiScope.Name]);

        var roleId = await CreateRoleAsync();
        var permissionId = await GetPermissionIdAsync(permission);

        using var response = await SendAsync(HttpMethod.Put, $"/api/roles/{roleId}/permissions/{permissionId}", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(PermissionNames.Webhooks.Manage)]
    [InlineData(PermissionNames.Clients.ManageFirstParty)]
    public async Task AssigningARoleWithAnAdministratorOnlyPermission_IsOnlyAllowedForAdministrators(string permission)
    {
        var adminToken = await factory.IssueAccessTokenAsync(await factory.CreateAdministratorAsync(), [AdminApiScope.Name]);
        var roleId = await CreateRoleAsync();
        var permissionId = await GetPermissionIdAsync(permission);

        using (var added = await SendAsync(HttpMethod.Put, $"/api/roles/{roleId}/permissions/{permissionId}", adminToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, added.StatusCode);
        }

        // Holds every Permission of the Role, but may not hand out this one through it.
        var callerToken = await factory.IssueAccessTokenAsync(
            await factory.CreateUserAsync(PermissionNames.Users.AssignRoles, permission),
            [AdminApiScope.Name]);
        var targetId = await factory.CreateUserAsync();

        using var response = await SendAsync(HttpMethod.Put, $"/api/users/{targetId}/roles/{roleId}", callerToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Enable_DoesNotDeliverEventsThatOccurredWhileDisabled()
    {
        var token = await CreateAdminTokenAsync();
        var prefix = $"disabled-{Guid.NewGuid():N}";
        var url = $"https://siem.test/{Guid.NewGuid():N}";
        var webhook = await CreateWebhookAsync(token, url, eventTypes: [$"{prefix}.*"]);

        using (var disabled = await SendAsync(HttpMethod.Post, $"/api/webhooks/{webhook.Id}/disable", token))
        {
            Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        }

        await RecordAsync($"{prefix}.while-disabled");

        using (var enabled = await SendAsync(HttpMethod.Post, $"/api/webhooks/{webhook.Id}/enable", token))
        {
            Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        }

        await factory.DeliverWebhooksAsync();

        Assert.Empty(factory.WebhookReceiver.ReceivedFor(url));

        await RecordAsync($"{prefix}.after-enable");

        await factory.DeliverWebhooksAsync();

        var message = Assert.Single(factory.WebhookReceiver.ReceivedFor(url));
        Assert.Equal($"{prefix}.after-enable", JsonDocument.Parse(message.Body).RootElement.GetProperty("type").GetString());
    }

    private static void AssertSignature(ReceivedWebhook message, string secret)
    {
        var key = Convert.FromBase64String(secret["whsec_".Length..]);
        var content = Encoding.UTF8.GetBytes($"{message.Id}.{message.Timestamp}.").Concat(message.Body).ToArray();
        var expected = "v1," + Convert.ToBase64String(HMACSHA256.HashData(key, content));

        Assert.Contains(expected, message.Signature!.Split(' '));
    }

    private async Task<string> CreateAdminTokenAsync()
    {
        return await factory.IssueAccessTokenAsync(
            await factory.CreateUserAsync(
                PermissionNames.Webhooks.Read,
                PermissionNames.Webhooks.Manage,
                PermissionNames.Audit.Read,
                PermissionNames.Roles.Create,
                PermissionNames.Roles.GrantPermissions),
            [AdminApiScope.Name]);
    }

    private async Task<CreatedWebhook> CreateWebhookAsync(
        string token,
        string url,
        string[]? eventTypes = null,
        string? outcome = null)
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/webhooks", token, new
        {
            name = "Test SIEM",
            url,
            eventTypes = eventTypes ?? [],
            outcome,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        return new CreatedWebhook(body.GetProperty("id").GetGuid(), body.GetProperty("secret").GetString()!);
    }

    private async Task<JsonElement> GetWebhookAsync(string token, Guid id)
    {
        using var response = await SendAsync(HttpMethod.Get, $"/api/webhooks/{id}", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone();
    }

    private async Task<List<JsonElement>> GetDeliveriesAsync(string token, Guid id)
    {
        using var response = await SendAsync(HttpMethod.Get, $"/api/webhooks/{id}/deliveries", token);
        var page = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

        return page.GetProperty("items").EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private async Task<Guid> CreateRoleAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var role = Role.Create($"webhook-test-{Guid.NewGuid():N}", "Webhook Test");

        context.Roles.Add(role);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        return role.Id;
    }

    private async Task<Guid> GetPermissionIdAsync(string name)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.Permissions.Where(permission => permission.Name == name).Select(permission => permission.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task RecordAsync(string type, AuditOutcome outcome = AuditOutcome.Succeeded)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IAuditLog>()
            .RecordNowAsync(new AuditEntry(type, Details: "test") { Outcome = outcome }, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string token, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed record CreatedWebhook(Guid Id, string Secret);

    /// <summary>
    ///     Accepts every message, and deletes a webhook while the messages are sent.
    /// </summary>
    private sealed class DeletingWebhookSender(IServiceProvider services, Guid webhookId) : IWebhookSender
    {
        public List<Guid> SentTo { get; } = [];

        public async Task<WebhookSendResult> SendAsync(Webhook webhook, Guid messageId, DateTime now, byte[] body, CancellationToken cancellationToken = default)
        {
            // Before the first await: the deliverer starts the sends one after another.
            SentTo.Add(webhook.Id);

            await using var scope = services.CreateAsyncScope();

            await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Webhooks
                .Where(candidate => candidate.Id == webhookId)
                .ExecuteDeleteAsync(cancellationToken);

            return new WebhookSendResult(200, null);
        }
    }
}
