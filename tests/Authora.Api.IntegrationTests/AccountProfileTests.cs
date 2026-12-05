// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;

using Authora.Api.Authentication;
using Authora.Api.Pages.Account;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the account page, where a signed-in User changes their name, and the page where they change their Email
///     after entering their password.
/// </summary>
/// <param name="factory">The Api under test.</param>
public sealed class AccountProfileTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Password = "correct-horse-battery-staple";

    // Cookies are sent explicitly, so each request uses exactly the Session of the test.
    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    [Theory]
    [InlineData(AccountModel.PagePath)]
    [InlineData(ChangeEmailModel.PagePath)]
    public async Task Pages_WithoutSession_RedirectToSignIn(string path)
    {
        using var response = await _client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(SessionAuthenticationHandler.SignInPath, response.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AccountPage_ShowsNameAndEmail()
    {
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        var (status, html) = await GetAsync(AccountModel.PagePath, session);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Test User", html, StringComparison.Ordinal);
        Assert.Contains(email, html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{ChangeEmailModel.PagePath}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateName_SavesTrimmedNames_AndRecordsTheChangedFields()
    {
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        var (status, html) = await PostAsync(AccountModel.PagePath, session, [new("FirstName", "  Ada "), new("LastName", "User")]);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(AccountModel.SavedMessage, html, StringComparison.Ordinal);

        var user = await GetUserAsync(userId);
        Assert.Equal("Ada", user.FirstName);
        Assert.Equal("User", user.LastName);

        var updated = Assert.Single(await GetEventsAsync(AuditEventTypes.Account.ProfileUpdated, userId));
        Assert.Equal(AuditOutcome.Succeeded, updated.Outcome);
        Assert.Equal(userId, updated.ActorUserId);
        Assert.Equal("Fields: First Name", updated.Details);
    }

    [Fact]
    public async Task UpdateName_WithoutChange_RecordsNothing()
    {
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        var (status, html) = await PostAsync(AccountModel.PagePath, session, [new("FirstName", "Test"), new("LastName", "User")]);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.DoesNotContain(AccountModel.SavedMessage, html, StringComparison.Ordinal);
        Assert.Empty(await GetEventsAsync(AuditEventTypes.Account.ProfileUpdated, userId));
    }

    [Theory]
    [InlineData("", "User")]
    [InlineData("Test", "   ")]
    public async Task UpdateName_WithEmptyName_IsRejected(string firstName, string lastName)
    {
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        var (status, html) = await PostAsync(AccountModel.PagePath, session, [new("FirstName", firstName), new("LastName", lastName)]);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("class=\"error\"", html, StringComparison.Ordinal);

        var user = await GetUserAsync(userId);
        Assert.Equal("Test", user.FirstName);
        Assert.Equal("User", user.LastName);
    }

    [Fact]
    public async Task ChangeEmail_SetsUnverifiedAddress_SendsLinkAndNotice_AndKeepsTheSession()
    {
        var (userId, oldEmail) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);
        var newEmail = $"{Guid.NewGuid():N}@example.org";

        await MarkEmailVerifiedAsync(userId);

        var (status, html) = await PostAsync(ChangeEmailModel.PagePath, session, [new("NewEmail", newEmail), new("CurrentPassword", Password)]);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Email address changed", html, StringComparison.Ordinal);

        var user = await GetUserAsync(userId);
        Assert.Equal(newEmail, user.Email);
        Assert.Null(user.EmailVerifiedAt);

        // The link to confirm goes to the new address, the notice to the old one.
        var verification = Assert.Single(await factory.EmailSender.WaitForAsync(newEmail));
        Assert.Equal("Confirm your email address", verification.Subject);

        var notice = Assert.Single(await factory.EmailSender.WaitForAsync(oldEmail));
        Assert.Equal("Your email address was changed", notice.Subject);
        Assert.Contains(newEmail, notice.TextBody, StringComparison.Ordinal);

        // The User is the same: the Session stays valid and shows the new address.
        var (pageStatus, page) = await GetAsync(AccountModel.PagePath, session);
        Assert.Equal(HttpStatusCode.OK, pageStatus);
        Assert.Contains(newEmail, page, StringComparison.Ordinal);

        var changed = Assert.Single(await GetEventsAsync(AuditEventTypes.Account.EmailChanged, userId));
        Assert.Equal(AuditOutcome.Succeeded, changed.Outcome);
        Assert.DoesNotContain(newEmail, changed.Details ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(oldEmail, changed.Details ?? string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, changed.Details ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangeEmail_BeyondTheLinksPerHour_ChangesTheAddress_WithoutAnotherLink()
    {
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        // A change of case only keeps an unverified address unverified and sends a link each time, up to the limit (3).
        string[] variants = [email.ToUpperInvariant(), email, email.ToUpperInvariant()];

        foreach (var variant in variants)
        {
            var (sentStatus, sentPage) = await PostAsync(ChangeEmailModel.PagePath, session, [new("NewEmail", variant), new("CurrentPassword", Password)]);

            Assert.Equal(HttpStatusCode.OK, sentStatus);
            Assert.Contains("We sent a link to the new address", sentPage, StringComparison.Ordinal);
        }

        var (status, html) = await PostAsync(ChangeEmailModel.PagePath, session, [new("NewEmail", email), new("CurrentPassword", Password)]);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Email address changed", html, StringComparison.Ordinal);
        Assert.Contains("we did not send another one", html, StringComparison.Ordinal);
        Assert.Equal(email, (await GetUserAsync(userId)).Email);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
            var links = await context.EmailTokens.AsNoTracking()
                .CountAsync(token => token.UserId == userId && token.Purpose == EmailTokenPurpose.EmailVerification, TestContext.Current.CancellationToken);

            Assert.Equal(variants.Length, links);
        }

        var notSent = Assert.Single(await GetEventsAsync(AuditEventTypes.Account.EmailVerificationRequested, userId));
        Assert.Equal(AuditOutcome.Failed, notSent.Outcome);
        Assert.Equal("Too many verification links in the last hour", notSent.Details);
    }

    [Fact]
    public async Task ChangeEmail_WithWrongPassword_KeepsAddress_AndCountsTheAttempt()
    {
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        var (status, html) = await PostAsync(
            ChangeEmailModel.PagePath, session, [new("NewEmail", $"{Guid.NewGuid():N}@example.org"), new("CurrentPassword", "not-the-password")]);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(ChangeEmailModel.WrongPasswordMessage, html, StringComparison.Ordinal);

        var user = await GetUserAsync(userId);
        Assert.Equal(email, user.Email);
        Assert.Equal(1, user.FailedLoginCount);

        var failed = Assert.Single(await GetEventsAsync(AuditEventTypes.Account.EmailChanged, userId));
        Assert.Equal(AuditOutcome.Failed, failed.Outcome);
        Assert.StartsWith("Wrong current password", failed.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangeEmail_ToAddressOfAnotherUser_IsRejected()
    {
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        var (_, otherEmail) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        var (status, html) = await PostAsync(
            ChangeEmailModel.PagePath, session, [new("NewEmail", otherEmail.ToUpperInvariant()), new("CurrentPassword", Password)]);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(ChangeEmailModel.EmailTakenMessage, html, StringComparison.Ordinal);
        Assert.Equal(email, (await GetUserAsync(userId)).Email);
    }

    [Fact]
    public async Task ChangeEmail_WithoutPassword_AsksToSetOneFirst()
    {
        Guid userId;
        string email;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
            var user = User.CreateWithoutPassword($"{Guid.NewGuid():N}@example.com", "Test", "User");

            context.Users.Add(user);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);

            (userId, email) = (user.Id, user.Email);
        }

        var session = await factory.CreateSessionAsync(userId);

        var (pageStatus, page) = await GetAsync(ChangeEmailModel.PagePath, session);
        Assert.Equal(HttpStatusCode.OK, pageStatus);
        Assert.Contains($"href=\"{PasswordModel.PagePath}\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"NewEmail\"", page, StringComparison.Ordinal);

        // A crafted request changes nothing either. The page has no form, so the antiforgery token comes from another.
        var (status, _) = await PostAsync(
            ChangeEmailModel.PagePath,
            session,
            [new("NewEmail", $"{Guid.NewGuid():N}@example.org"), new("CurrentPassword", "anything")],
            tokenPath: AccountModel.PagePath);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(email, (await GetUserAsync(userId)).Email);
    }

    private async Task<(HttpStatusCode Status, string Html)> GetAsync(string path, string sessionToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}");

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    // Opens the page like a browser for its antiforgery token, then submits the form.
    private async Task<(HttpStatusCode Status, string Html)> PostAsync(
        string path,
        string sessionToken,
        KeyValuePair<string, string>[] fields,
        string? tokenPath = null)
    {
        string antiforgeryToken;
        string antiforgeryCookie;

        using (var pageRequest = new HttpRequestMessage(HttpMethod.Get, tokenPath ?? path))
        {
            pageRequest.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}");

            using var page = await _client.SendAsync(pageRequest, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, page.StatusCode);

            (antiforgeryToken, antiforgeryCookie) = await AuthorizationCodeFlow.ReadAntiforgeryAsync(page);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new FormUrlEncodedContent([.. fields, new("__RequestVerificationToken", antiforgeryToken)])
        };
        request.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}; {antiforgeryCookie}");

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private async Task<User> GetUserAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.Users.AsNoTracking().SingleAsync(user => user.Id == userId, TestContext.Current.CancellationToken);
    }

    private async Task MarkEmailVerifiedAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var user = await context.Users.SingleAsync(user => user.Id == userId, TestContext.Current.CancellationToken);

        user.MarkEmailVerified(DateTime.UtcNow);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<AuditEvent>> GetEventsAsync(string type, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        return await context.AuditEvents.AsNoTracking()
            .Where(auditEvent => auditEvent.Type == type && auditEvent.TargetId == userId.ToString())
            .ToListAsync(TestContext.Current.CancellationToken);
    }
}
