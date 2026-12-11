// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Email;
using Authora.Core.Application.EmailTemplates.SendTest;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Telemetry;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the Admin API of the email texts: overrides of every email, the fallback to the built-in texts, the
///     validation of placeholders, test emails, Permissions and audit events.
/// </summary>
public sealed class EmailTemplateAdminTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string BasePath = "/api/email-templates";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static TheoryData<EmailType> AllTypes => [.. Enum.GetValues<EmailType>()];

    [Fact]
    public async Task GetAll_ListsEveryEmail()
    {
        var token = await CreateAdministratorTokenAsync();

        using var response = await SendAsync(token, HttpMethod.Get, BasePath);
        var emails = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            EmailCatalog.All.Select(definition => definition.Slug),
            emails.EnumerateArray().Select(email => email.GetProperty("type").GetString()));
        Assert.Equal(11, emails.GetArrayLength());
    }

    [Fact]
    public async Task Get_ReturnsTheBuiltInTexts_PlaceholdersAndPreview()
    {
        var token = await CreateAdministratorTokenAsync();

        using var response = await SendAsync(token, HttpMethod.Get, $"{BasePath}/sign-in-code");
        var email = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(email.GetProperty("customized").GetBoolean());
        Assert.Equal("Code", email.GetProperty("action").GetString());
        Assert.Equal("en", email.GetProperty("language").GetString());
        Assert.Equal("Your code to sign in", email.GetProperty("texts").GetProperty("subject").GetString());
        Assert.Equal(JsonValueKind.Null, email.GetProperty("texts").GetProperty("buttonText").ValueKind);
        Assert.Equal(email.GetProperty("defaults").ToString(), email.GetProperty("texts").ToString());
        Assert.Equal("123456", email.GetProperty("preview").GetProperty("code").GetString());

        var placeholders = email.GetProperty("placeholders").EnumerateArray().ToList();
        Assert.Contains(placeholders, placeholder => placeholder.GetProperty("name").GetString() == "validFor");
        Assert.Contains(placeholders, placeholder => placeholder.GetProperty("name").GetString() == "issuer"
            && placeholder.GetProperty("example").GetString() == AuthoraApiFactory.Issuer);
    }

    [Fact]
    public async Task UnknownEmail_IsNotFound()
    {
        var token = await CreateAdministratorTokenAsync();

        Assert.Equal(HttpStatusCode.NotFound, await SendForStatusAsync(token, HttpMethod.Get, $"{BasePath}/newsletter"));
        Assert.Equal(HttpStatusCode.NotFound, await SendForStatusAsync(token, HttpMethod.Put, $"{BasePath}/newsletter", new { subject = "x" }));
        Assert.Equal(HttpStatusCode.NotFound, await SendForStatusAsync(token, HttpMethod.Delete, $"{BasePath}/newsletter"));
        Assert.Equal(HttpStatusCode.NotFound, await SendForStatusAsync(token, HttpMethod.Post, $"{BasePath}/newsletter/test"));
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public async Task Override_IsUsedForTheEmail_AndResetRestoresTheBuiltInTexts(EmailType type)
    {
        var token = await CreateAdministratorTokenAsync();
        var definition = EmailCatalog.Get(type);
        var path = $"{BasePath}/{definition.Slug}";

        try
        {
            using (var put = await SendAsync(token, HttpMethod.Put, path, new
            {
                subject = $"{definition.Name} for {{{{user.firstName}}}}",
                intro = "Dear {{user.firstName}},\r\n\r\nhere is your email from {{productName}}.",
                buttonText = definition.HasButton ? "Continue" : null,
                outro = "Regards"
            }))
            {
                var saved = await put.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

                Assert.Equal(HttpStatusCode.OK, put.StatusCode);
                Assert.True(saved.GetProperty("customized").GetBoolean());
                Assert.Equal("Dear {{user.firstName}},\n\nhere is your email from {{productName}}.", saved.GetProperty("texts").GetProperty("intro").GetString());
            }

            var message = await ComposeAsync(type);

            Assert.Equal($"{definition.Name} for Ada", message.Subject);
            Assert.StartsWith("Dear Ada,\r\n\r\nhere is your email from Authora.\r\n\r\n", message.TextBody, StringComparison.Ordinal);
            Assert.EndsWith("Regards\r\n", message.TextBody, StringComparison.Ordinal);

            if (definition.HasButton)
            {
                Assert.Contains(">Continue</a>", message.HtmlBody, StringComparison.Ordinal);
            }

            Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Delete, path));

            var builtIn = await ComposeAsync(type);

            Assert.Equal(EmailText.FillLine(definition.Defaults.Subject, new Dictionary<string, string?>()), builtIn.Subject);
            Assert.StartsWith("Hello Ada,", builtIn.TextBody, StringComparison.Ordinal);
        }
        finally
        {
            await ResetAsync(token, type);
        }
    }

    [Fact]
    public async Task EmptyTexts_KeepTheBuiltInOnes()
    {
        var token = await CreateAdministratorTokenAsync();

        try
        {
            using var put = await SendAsync(token, HttpMethod.Put, $"{BasePath}/password-reset", new { subject = "New subject", intro = "  ", buttonText = (string?)null });
            Assert.Equal(HttpStatusCode.OK, put.StatusCode);

            var message = await ComposeAsync(EmailType.PasswordReset);

            Assert.Equal("New subject", message.Subject);
            Assert.StartsWith("Hello Ada,\r\n\r\nsomeone asked to reset the password", message.TextBody, StringComparison.Ordinal);
            Assert.Contains(">Choose a new password</a>", message.HtmlBody, StringComparison.Ordinal);
        }
        finally
        {
            await ResetAsync(token, EmailType.PasswordReset);
        }
    }

    [Fact]
    public async Task Override_ReachesTheRealEmail()
    {
        var token = await CreateAdministratorTokenAsync();
        var (userId, email) = await factory.CreateUserWithPasswordAsync("correct-horse-battery-staple");

        try
        {
            using (var put = await SendAsync(token, HttpMethod.Put, $"{BasePath}/password-reset", new
            {
                subject = "Your {{productName}} password",
                intro = "Hi {{user.firstName}}, the link works for {{validFor}}:",
                buttonText = "Reset now",
                outro = "Thanks"
            }))
            {
                Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            }

            Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Post, $"/api/users/{userId}/password-reset"));

            var message = Assert.Single(factory.EmailSender.SentTo(email));

            Assert.Equal("Your Authora password", message.Subject);
            Assert.StartsWith("Hi Test, the link works for ", message.TextBody, StringComparison.Ordinal);
            Assert.Contains("/account/reset-password?token=", message.TextBody, StringComparison.Ordinal);
            Assert.Contains(">Reset now</a>", message.HtmlBody, StringComparison.Ordinal);
            Assert.Equal(AuthoraMetrics.EmailPurposes.PasswordReset, message.Purpose);
        }
        finally
        {
            await ResetAsync(token, EmailType.PasswordReset);
        }
    }

    [Fact]
    public async Task Values_AreHtmlEncoded_InACustomizedEmail()
    {
        var token = await CreateAdministratorTokenAsync();

        try
        {
            using (var put = await SendAsync(token, HttpMethod.Put, $"{BasePath}/password-changed", new
            {
                intro = "<b>Hello</b> {{user.firstName}}"
            }))
            {
                Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            }

            await using var scope = factory.Services.CreateAsyncScope();
            var composer = scope.ServiceProvider.GetRequiredService<EmailComposer>();
            var user = User.Create("eve@example.com", "<script>alert(1)</script>", "Lovelace", "hash");

            var message = await composer.ComposeAsync(EmailContents.PasswordChanged(user, DateTime.UtcNow), Cancellation);

            Assert.Contains("<p>&lt;b&gt;Hello&lt;/b&gt; &lt;script&gt;alert(1)&lt;/script&gt;</p>", message.HtmlBody, StringComparison.Ordinal);
            Assert.DoesNotContain("<script>", message.HtmlBody, StringComparison.Ordinal);
        }
        finally
        {
            await ResetAsync(token, EmailType.PasswordChanged);
        }
    }

    [Theory]
    [InlineData("password-reset", "subject", "Reset {{user.password}}", "unknown placeholder {{user.password}}")]
    [InlineData("password-reset", "intro", "{{oldEmail}}", "unknown placeholder {{oldEmail}}")]
    [InlineData("password-changed", "outro", "Valid for {{validFor}}", "unknown placeholder {{validFor}}")]
    [InlineData("password-changed", "buttonText", "Open", "has no button")]
    [InlineData("password-reset", "subject", "Two\nlines", "single line")]
    public async Task InvalidTexts_AreRejected(string type, string field, string text, string expected)
    {
        var token = await CreateAdministratorTokenAsync();
        var before = await CountEventsAsync(AuditEventTypes.EmailTemplates.Updated);

        using var response = await SendAsync(token, HttpMethod.Put, $"{BasePath}/{type}", new Dictionary<string, string> { [field] = text });
        var body = await response.Content.ReadAsStringAsync(Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(expected, body, StringComparison.Ordinal);
        Assert.Equal(before, await CountEventsAsync(AuditEventTypes.EmailTemplates.Updated));

        // The test email checks the texts like saving.
        Assert.Equal(
            HttpStatusCode.BadRequest,
            await SendForStatusAsync(token, HttpMethod.Post, $"{BasePath}/{type}/test", new Dictionary<string, string> { [field] = text }));
    }

    [Fact]
    public async Task TooLongText_IsRejected()
    {
        var token = await CreateAdministratorTokenAsync();

        Assert.Equal(
            HttpStatusCode.BadRequest,
            await SendForStatusAsync(token, HttpMethod.Put, $"{BasePath}/password-reset", new { intro = new string('a', EmailTemplate.ParagraphsMaxLength + 1) }));
    }

    [Fact]
    public async Task UpdateAndReset_AreAudited_AndNoOpsAreNot()
    {
        var adminId = await factory.CreateAdministratorAsync();
        var token = await factory.IssueAccessTokenAsync(adminId, [AdminApiScope.Name]);
        var path = $"{BasePath}/account-approved";
        var updated = await CountEventsAsync(AuditEventTypes.EmailTemplates.Updated);
        var reset = await CountEventsAsync(AuditEventTypes.EmailTemplates.Reset);

        // Nothing to reset, and empty texts change nothing.
        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Delete, path));
        Assert.Equal(HttpStatusCode.OK, await SendForStatusAsync(token, HttpMethod.Put, path, new { subject = "" }));
        Assert.Equal(updated, await CountEventsAsync(AuditEventTypes.EmailTemplates.Updated));
        Assert.Equal(reset, await CountEventsAsync(AuditEventTypes.EmailTemplates.Reset));

        var body = new { subject = "Welcome aboard", intro = "Hi {{user.firstName}}\nline two" };
        Assert.Equal(HttpStatusCode.OK, await SendForStatusAsync(token, HttpMethod.Put, path, body));
        Assert.Equal(HttpStatusCode.OK, await SendForStatusAsync(token, HttpMethod.Put, path, body));
        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Delete, path));
        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Delete, path));

        await using var scope = factory.Services.CreateAsyncScope();
        var events = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents.AsNoTracking()
            .Where(entry => entry.TargetType == AuditTargetTypes.EmailTemplate && entry.TargetId == "account-approved"
                // Other tests of this class change the same email; only the events of this administrator count.
                && entry.ActorUserId == adminId)
            .OrderBy(entry => entry.OccurredAt).ThenBy(entry => entry.Id)
            .ToListAsync(Cancellation);

        Assert.Equal([AuditEventTypes.EmailTemplates.Updated, AuditEventTypes.EmailTemplates.Reset], events.Select(entry => entry.Type));
        Assert.Equal("Language en, subject 'Welcome aboard', button built-in, intro 'Hi {{user.firstName}}\\nline two', outro built-in", events[0].Details);
    }

    [Fact]
    public async Task ConcurrentSaves_DoNotMixTexts_TheLaterOneConflicts()
    {
        var token = await CreateAdministratorTokenAsync();

        try
        {
            Assert.Equal(HttpStatusCode.OK, await SendForStatusAsync(token, HttpMethod.Put, $"{BasePath}/registration", new { subject = "Original" }));

            // Two requests load the template before either saves, as concurrent requests would.
            await using var first = factory.Services.CreateAsyncScope();
            await using var second = factory.Services.CreateAsyncScope();
            var firstRepository = first.ServiceProvider.GetRequiredService<Core.Abstractions.IEmailTemplateRepository>();
            var secondRepository = second.ServiceProvider.GetRequiredService<Core.Abstractions.IEmailTemplateRepository>();
            var firstTemplate = await firstRepository.GetForUpdate(EmailType.Registration, EmailTemplate.DefaultLanguage, Cancellation);
            var secondTemplate = await secondRepository.GetForUpdate(EmailType.Registration, EmailTemplate.DefaultLanguage, Cancellation);

            firstTemplate!.SetTexts("First", null, null, null);
            secondTemplate!.SetTexts("Original", "Second intro", null, null);

            await firstRepository.SaveChangesAsync(Cancellation);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondRepository.SaveChangesAsync(Cancellation));

            var message = await ComposeAsync(EmailType.Registration);

            Assert.Equal("First", message.Subject);
            Assert.StartsWith("Hello Ada,", message.TextBody, StringComparison.Ordinal);
        }
        finally
        {
            await ResetAsync(token, EmailType.Registration);
        }
    }

    [Fact]
    public async Task TestEmail_GoesToTheCaller_WithSampleValues()
    {
        var adminId = await factory.CreateAdministratorAsync();
        var token = await factory.IssueAccessTokenAsync(adminId, [AdminApiScope.Name]);
        var admin = await GetUserAsync(adminId);

        try
        {
            using (var put = await SendAsync(token, HttpMethod.Put, $"{BasePath}/sign-in-code", new { subject = "Saved {{user.firstName}}" }))
            {
                Assert.Equal(HttpStatusCode.OK, put.StatusCode);
            }

            // Without a body: the saved texts.
            Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Post, $"{BasePath}/sign-in-code/test"));

            // With a body: the texts to try, not saved.
            Assert.Equal(
                HttpStatusCode.NoContent,
                await SendForStatusAsync(token, HttpMethod.Post, $"{BasePath}/password-reset/test", new { subject = "Draft for {{user.email}}" }));

            var sent = await factory.EmailSender.WaitForAsync(admin.Email, 2);

            Assert.Equal($"{SendTestEmailService.SubjectPrefix}Saved {admin.FirstName}", sent[0].Subject);
            Assert.Contains("\r\n123456\r\n", sent[0].TextBody, StringComparison.Ordinal);
            Assert.Equal(AuthoraMetrics.EmailPurposes.Test, sent[0].Purpose);

            Assert.Equal($"{SendTestEmailService.SubjectPrefix}Draft for {admin.Email}", sent[1].Subject);
            Assert.Contains($"{AuthoraApiFactory.Issuer}/account/login", sent[1].TextBody, StringComparison.Ordinal);
            Assert.DoesNotContain("token=", sent[1].TextBody, StringComparison.Ordinal);

            Assert.Equal("Reset your password", (await ComposeAsync(EmailType.PasswordReset)).Subject);
        }
        finally
        {
            await ResetAsync(token, EmailType.SignInCode);
        }
    }

    [Fact]
    public async Task TestEmail_WithoutEmailDelivery_IsAConflict()
    {
        var token = await CreateAdministratorTokenAsync();

        factory.EmailSender.IsEnabled = false;

        try
        {
            Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(token, HttpMethod.Post, $"{BasePath}/password-reset/test"));
        }
        finally
        {
            factory.EmailSender.IsEnabled = true;
        }
    }

    [Fact]
    public async Task TestEmail_WhenTheMailServerFails_IsABadGateway()
    {
        var token = await CreateAdministratorTokenAsync();

        factory.EmailSender.Fail = true;

        try
        {
            Assert.Equal(HttpStatusCode.BadGateway, await SendForStatusAsync(token, HttpMethod.Post, $"{BasePath}/password-reset/test"));
        }
        finally
        {
            factory.EmailSender.Fail = false;
        }
    }

    [Fact]
    public async Task Endpoints_NeedTheirPermissions()
    {
        var nobody = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.Users.Read), [AdminApiScope.Name]);
        var reader = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.EmailTemplates.Read), [AdminApiScope.Name]);
        var updater = await factory.IssueAccessTokenAsync(
            await factory.CreateUserAsync(PermissionNames.EmailTemplates.Read, PermissionNames.EmailTemplates.Update),
            [AdminApiScope.Name]);
        var path = $"{BasePath}/email-changed";
        var body = new { subject = "Changed" };

        try
        {
            Assert.Equal(HttpStatusCode.Forbidden, await SendForStatusAsync(nobody, HttpMethod.Get, BasePath));
            Assert.Equal(HttpStatusCode.Forbidden, await SendForStatusAsync(nobody, HttpMethod.Get, path));

            Assert.Equal(HttpStatusCode.OK, await SendForStatusAsync(reader, HttpMethod.Get, BasePath));
            Assert.Equal(HttpStatusCode.OK, await SendForStatusAsync(reader, HttpMethod.Get, path));
            Assert.Equal(HttpStatusCode.Forbidden, await SendForStatusAsync(reader, HttpMethod.Put, path, body));
            Assert.Equal(HttpStatusCode.Forbidden, await SendForStatusAsync(reader, HttpMethod.Delete, path));
            Assert.Equal(HttpStatusCode.Forbidden, await SendForStatusAsync(reader, HttpMethod.Post, $"{path}/test"));

            Assert.Equal(HttpStatusCode.OK, await SendForStatusAsync(updater, HttpMethod.Put, path, body));
            Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(updater, HttpMethod.Post, $"{path}/test"));
            Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(updater, HttpMethod.Delete, path));
        }
        finally
        {
            await ResetAsync(await CreateAdministratorTokenAsync(), EmailType.EmailChanged);
        }
    }

    [Fact]
    public async Task Permissions_AreSeeded()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var names = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Permissions
            .Select(permission => permission.Name)
            .ToListAsync(Cancellation);

        Assert.Contains(PermissionNames.EmailTemplates.Read, names);
        Assert.Contains(PermissionNames.EmailTemplates.Update, names);
    }

    private async Task<EmailMessage> ComposeAsync(EmailType type)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<EmailComposer>().ComposeAsync(EmailTemplateTests.SampleContent(type), Cancellation);
    }

    private async Task ResetAsync(string token, EmailType type)
    {
        using var response = await SendAsync(token, HttpMethod.Delete, $"{BasePath}/{EmailCatalog.Get(type).Slug}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<User> GetUserAsync(Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users.AsNoTracking().SingleAsync(user => user.Id == id, Cancellation);
    }

    private async Task<int> CountEventsAsync(string type)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents.CountAsync(entry => entry.Type == type, Cancellation);
    }

    private async Task<string> CreateAdministratorTokenAsync()
        => await factory.IssueAccessTokenAsync(await factory.CreateAdministratorAsync(), [AdminApiScope.Name]);

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, HandleCookies = false });
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.SendAsync(request, Cancellation);
    }

    private async Task<HttpStatusCode> SendForStatusAsync(string token, HttpMethod method, string path, object? body = null)
    {
        using var response = await SendAsync(token, method, path, body);

        return response.StatusCode;
    }
}
