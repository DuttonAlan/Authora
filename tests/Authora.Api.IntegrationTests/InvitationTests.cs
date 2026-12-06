// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

using Authora.Api.Pages.Account;
using Authora.Core.Abstractions;
using Authora.Core.Application.Account;
using Authora.Core.Application.Account.AcceptInvitation;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the invitations by email: creating a User without a password, the link, and sending it again.
/// </summary>
public sealed partial class InvitationTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Password = "a-brand-new-long-password";

    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Fact]
    public async Task InvitedUser_ChoosesPassword_AndHasAVerifiedEmail()
    {
        var token = await CreateAdministratorTokenAsync();
        var (id, email, sent) = await InviteAsync(token);

        Assert.True(sent);
        Assert.True((await GetUserAsync(token, id)).GetProperty("invitationPending").GetBoolean());

        // Only the invitation, no separate link to verify the address.
        var message = Assert.Single(factory.EmailSender.SentTo(email));

        Assert.Equal("Set up your account", message.Subject);
        Assert.Contains("within 7 days", message.TextBody, StringComparison.Ordinal);

        // A refused password does not use up the link.
        var (_, refused) = await AcceptAsync(ReadToken(message), "password1234");
        Assert.Contains("Choose a password for", refused, StringComparison.Ordinal);

        var (status, html) = await AcceptAsync(ReadToken(message), Password);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Your account is ready", html, StringComparison.Ordinal);

        var user = await GetUserAsync(token, id);

        Assert.True(user.GetProperty("hasPassword").GetBoolean());
        Assert.True(user.GetProperty("emailVerified").GetBoolean());
        Assert.False(user.GetProperty("invitationPending").GetBoolean());
        Assert.True(await HasPasswordAsync(id, Password));
        Assert.Equal(1, await CountEventsAsync(AuditEventTypes.Users.InvitationSent, id));
        Assert.Equal(1, await CountEventsAsync(AuditEventTypes.Account.InvitationAccepted, id));

        // The link works once.
        Assert.Contains(InvitationModel.InvalidLinkMessage, await GetPageAsync(ReadToken(message)), StringComparison.Ordinal);
        Assert.False(await RedeemDirectlyAsync(ReadToken(message)));
    }

    [Fact]
    public async Task AssigningARole_KeepsTheInvitation_DeactivatingEndsIt()
    {
        var token = await CreateAdministratorTokenAsync();
        var (id, email, _) = await InviteAsync(token);
        var link = ReadToken(Assert.Single(factory.EmailSender.SentTo(email)));

        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(token, HttpMethod.Put, $"/api/users/{id}/roles/{await GetAdministratorRoleIdAsync()}"));
        Assert.Contains("Choose a password for", await GetPageAsync(link), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(token, HttpMethod.Post, $"/api/users/{id}/deactivate"));
        Assert.Contains(InvitationModel.InvalidLinkMessage, await GetPageAsync(link), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(token, HttpMethod.Post, $"/api/users/{id}/invitation"));
    }

    [Fact]
    public async Task SendingAgain_ReplacesTheEarlierInvitation()
    {
        var token = await CreateAdministratorTokenAsync();
        var (id, email, _) = await InviteAsync(token);

        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(token, HttpMethod.Post, $"/api/users/{id}/invitation"));

        var messages = factory.EmailSender.SentTo(email);

        Assert.Equal(2, messages.Count);
        Assert.Contains(InvitationModel.InvalidLinkMessage, await GetPageAsync(ReadToken(messages[0])), StringComparison.Ordinal);
        Assert.Contains("Choose a password for", await GetPageAsync(ReadToken(messages[1])), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendingAgain_NeedsAnOpenInvitation_AndThePermissions()
    {
        var token = await CreateAdministratorTokenAsync();
        var (withPassword, _) = await factory.CreateUserWithPasswordAsync(Password);

        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(token, HttpMethod.Post, $"/api/users/{withPassword}/invitation"));
        Assert.Equal(HttpStatusCode.NotFound, await SendAsync(token, HttpMethod.Post, $"/api/users/{Guid.NewGuid()}/invitation"));

        var (id, _, _) = await InviteAsync(token);
        var reader = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.Users.Read), [AdminApiScope.Name]);
        var creator = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.Users.Create), [AdminApiScope.Name]);

        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(reader, HttpMethod.Post, $"/api/users/{id}/invitation"));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(creator, HttpMethod.Post, $"/api/users/{id}/invitation"));

        // Once the invited User is an administrator, only administrators can send it.
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(token, HttpMethod.Put, $"/api/users/{id}/roles/{await GetAdministratorRoleIdAsync()}"));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(creator, HttpMethod.Post, $"/api/users/{id}/invitation"));
    }

    [Fact]
    public async Task ChangedEmail_GetsANewInvitation_AndNoVerificationLink()
    {
        var token = await CreateAdministratorTokenAsync();
        var (id, oldEmail, _) = await InviteAsync(token);
        var newEmail = NewEmail();

        Assert.True(await ChangeEmailAsync(token, id, newEmail));

        var message = Assert.Single(factory.EmailSender.SentTo(newEmail));

        Assert.Contains(InvitationModel.InvalidLinkMessage, await GetPageAsync(ReadToken(Assert.Single(factory.EmailSender.SentTo(oldEmail)))), StringComparison.Ordinal);
        Assert.Contains(newEmail, await GetPageAsync(ReadToken(message)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangedEmail_WithFailedDelivery_SaysSo()
    {
        var token = await CreateAdministratorTokenAsync();
        var (id, _, _) = await InviteAsync(token);
        factory.EmailSender.Fail = true;

        try
        {
            Assert.False(await ChangeEmailAsync(token, id, NewEmail()));
        }
        finally
        {
            factory.EmailSender.Fail = false;
        }
    }

    [Fact]
    public async Task UserChangedAtTheSameTime_KeepsTheInvitation()
    {
        var token = await CreateAdministratorTokenAsync();
        var (id, email, _) = await InviteAsync(token);
        var invitation = ReadToken(Assert.Single(factory.EmailSender.SentTo(email)));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var service = ActivatorUtilities.CreateInstance<AcceptInvitationService>(scope.ServiceProvider, new RacingPasswordHasher(factory.Services, id));

            await Assert.ThrowsAsync<ConflictException>(() =>
                service.ExecuteAsync(new AcceptInvitationRequest(invitation, Password), TestContext.Current.CancellationToken));
        }

        Assert.False(await HasAnyPasswordAsync(id));
        Assert.True(await RedeemDirectlyAsync(invitation));
        Assert.False(await RedeemDirectlyAsync(invitation));
    }

    [Fact]
    public async Task FailedDelivery_StillCreatesTheUser_AndSaysSo()
    {
        var token = await CreateAdministratorTokenAsync();
        factory.EmailSender.Fail = true;

        try
        {
            var (id, _, sent) = await InviteAsync(token);

            Assert.False(sent);
            Assert.Equal(HttpStatusCode.BadGateway, await SendAsync(token, HttpMethod.Post, $"/api/users/{id}/invitation"));

            factory.EmailSender.Fail = false;

            Assert.Equal(HttpStatusCode.NoContent, await SendAsync(token, HttpMethod.Post, $"/api/users/{id}/invitation"));
        }
        finally
        {
            factory.EmailSender.Fail = false;
        }
    }

    [Fact]
    public async Task WithoutEmailDelivery_APasswordIsRequired()
    {
        var token = await CreateAdministratorTokenAsync();
        factory.EmailSender.IsEnabled = false;

        try
        {
            var email = NewEmail();

            Assert.Equal(HttpStatusCode.BadRequest, await SendAsync(token, HttpMethod.Post, "/api/users", new { email, firstName = "Ada", lastName = "Lovelace" }));
            Assert.Equal(HttpStatusCode.Created, await SendAsync(token, HttpMethod.Post, "/api/users", new { email, firstName = "Ada", lastName = "Lovelace", password = Password }));
        }
        finally
        {
            factory.EmailSender.IsEnabled = true;
        }
    }

    [Fact]
    public async Task InvitedAdministrator_CountsAsAdministratorOnlyOnceTheyChoseAPassword()
    {
        var token = await CreateAdministratorTokenAsync();
        var (id, email, _) = await InviteAsync(token);
        var roleId = await GetAdministratorRoleIdAsync();

        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(token, HttpMethod.Put, $"/api/users/{id}/roles/{roleId}"));

        var before = await CountAdministratorsAsync(roleId);

        await AcceptAsync(ReadToken(Assert.Single(factory.EmailSender.SentTo(email))), Password);

        Assert.Equal(before + 1, await CountAdministratorsAsync(roleId));
    }

    [Fact]
    public async Task TokenOfAnotherPurpose_IsRejected()
    {
        var token = await CreateAdministratorTokenAsync();
        var (id, _, _) = await InviteAsync(token);

        await using var scope = factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users.SingleAsync(user => user.Id == id, TestContext.Current.CancellationToken);
        var reset = await scope.ServiceProvider.GetRequiredService<EmailTokenIssuer>()
            .IssueAsync(user, EmailTokenPurpose.PasswordReset, TimeSpan.FromMinutes(10), TestContext.Current.CancellationToken);

        Assert.False(await RedeemDirectlyAsync(reset));
        Assert.False(await HasAnyPasswordAsync(id));
    }

    [Theory]
    [InlineData("7.00:00:00", true)]
    [InlineData("30.00:00:00", true)]
    [InlineData("31.00:00:00", false)]
    [InlineData("00:30:00", false)]
    public void Options_LimitTheLifetime(string lifetime, bool valid)
    {
        var options = new InvitationOptions { LinkLifetime = TimeSpan.Parse(lifetime, System.Globalization.CultureInfo.InvariantCulture) };

        Assert.Equal(valid, new InvitationOptionsValidator().Validate(null, options).Succeeded);
    }

    [GeneratedRegex(@"https://\S+/account/invitation\?token=(?<token>[^\s""&<]+)")]
    private static partial Regex LinkPattern();

    private static string ReadToken(EmailMessage message)
    {
        var match = LinkPattern().Match(message.TextBody);

        Assert.True(match.Success, "The email contains no invitation.");

        return Uri.UnescapeDataString(match.Groups["token"].Value);
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static string PagePath(string token) => $"{InvitationLink.PagePath}?{InvitationLink.TokenParameter}={Uri.EscapeDataString(token)}";

    private async Task<string> CreateAdministratorTokenAsync()
        => await factory.IssueAccessTokenAsync(await factory.CreateAdministratorAsync(), [AdminApiScope.Name]);

    private async Task<(Guid Id, string Email, bool Sent)> InviteAsync(string accessToken)
    {
        var email = NewEmail();

        using var request = CreateRequest(accessToken, HttpMethod.Post, "/api/users", new { email, firstName = "Ada", lastName = "Lovelace" });
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

        return (created.GetProperty("id").GetGuid(), email, created.GetProperty("invitationSent").GetBoolean());
    }

    private async Task<bool> ChangeEmailAsync(string accessToken, Guid id, string email)
    {
        using var request = CreateRequest(accessToken, HttpMethod.Put, $"/api/users/{id}", new { email });
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("invitationSent").GetBoolean();
    }

    private async Task<HttpStatusCode> SendAsync(string accessToken, HttpMethod method, string path, object? body = null)
    {
        using var request = CreateRequest(accessToken, method, path, body);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        return response.StatusCode;
    }

    private static HttpRequestMessage CreateRequest(string accessToken, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return request;
    }

    private async Task<JsonElement> GetUserAsync(string accessToken, Guid id)
    {
        using var request = CreateRequest(accessToken, HttpMethod.Get, $"/api/users/{id}");
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private Task<string> GetPageAsync(string token)
        => _client.GetStringAsync(new Uri(PagePath(token), UriKind.Relative), TestContext.Current.CancellationToken);

    private async Task<(HttpStatusCode Status, string Html)> AcceptAsync(string token, string password)
    {
        using var page = await _client.GetAsync(PagePath(token), TestContext.Current.CancellationToken);

        var antiforgery = await AuthorizationCodeFlow.ReadAntiforgeryAsync(page);

        using var request = new HttpRequestMessage(HttpMethod.Post, InvitationLink.PagePath)
        {
            Content = new FormUrlEncodedContent(
            [
                new(InvitationLink.TokenParameter, token),
                new("NewPassword", password),
                new("ConfirmPassword", password),
                new("__RequestVerificationToken", antiforgery.Token)
            ])
        };
        request.Headers.Add("Cookie", antiforgery.Cookie);

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private async Task<bool> RedeemDirectlyAsync(string token)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AcceptInvitationService>()
            .ExecuteAsync(new AcceptInvitationRequest(token, Password), TestContext.Current.CancellationToken);
    }

    private async Task<bool> HasPasswordAsync(Guid id, string password)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users.SingleAsync(user => user.Id == id, TestContext.Current.CancellationToken);

        return scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Verify(user.PasswordHash!, password) != PasswordVerification.Failed;
    }

    private async Task<bool> HasAnyPasswordAsync(Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users
            .AnyAsync(user => user.Id == id && user.PasswordHash != null, TestContext.Current.CancellationToken);
    }

    private async Task<Guid> GetAdministratorRoleIdAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Roles
            .Where(role => role.Name == Role.AdministratorName)
            .Select(role => role.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> CountAdministratorsAsync(Guid roleId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IUserRepository>()
            .CountUsersWithRoleWhoCanSignIn(roleId, Guid.Empty, TestContext.Current.CancellationToken);
    }

    private async Task<int> CountEventsAsync(string type, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents
            .CountAsync(auditEvent => auditEvent.Type == type && auditEvent.TargetId == userId.ToString(), TestContext.Current.CancellationToken);
    }
}
