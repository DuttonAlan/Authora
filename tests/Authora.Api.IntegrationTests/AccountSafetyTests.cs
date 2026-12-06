// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Authora.Api.Authentication;
using Authora.Api.Commands;
using Authora.Api.Pages.Account;
using Authora.Core.Application.Account;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Mfa;
using Authora.Core.Application.Users.SetPassword;
using Authora.Core.Domain.Exceptions;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks that strangers cannot lock a User out of the browsers they use, that an administrator can be recovered on
///     the server, and that common passwords are refused.
/// </summary>
public sealed class AccountSafetyTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Password = "correct-horse-battery-staple";

    private const string WrongPassword = "a-wrong-password-123";

    private static readonly int MaxFailedAttempts = new SignInOptions().MaxFailedAttempts;

    [Fact]
    public async Task Lockout_ByAStranger_DoesNotLockOutAKnownBrowser()
    {
        var (_, email) = await factory.CreateUserWithPasswordAsync(Password);
        using var known = CreateBrowser();
        using var stranger = CreateBrowser();
        using var newBrowser = CreateBrowser();

        Assert.True(await SignInAsync(known, email, Password));
        await LockOutAsync(stranger, email);

        Assert.False(await SignInAsync(newBrowser, email, Password));
        Assert.True(await SignInAsync(known, email, Password));
    }

    [Fact]
    public async Task Lockout_InAKnownBrowser_IsItsOwn_AndAnAdministratorCanEndIt()
    {
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        using var known = CreateBrowser();
        using var other = CreateBrowser();

        Assert.True(await SignInAsync(known, email, Password));
        await LockOutAsync(known, email);

        Assert.False(await SignInAsync(known, email, Password));
        Assert.True(await SignInAsync(other, email, Password));

        var token = await factory.IssueAccessTokenAsync(
            await factory.CreateUserAsync(PermissionNames.Users.Read, PermissionNames.Users.ManageAccess),
            [AdminApiScope.Name]);

        using (var user = await SendAsync(HttpMethod.Get, $"/api/users/{userId}", token))
        {
            var json = await user.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

            Assert.True(json.GetProperty("lockoutEndAt").GetDateTime() > DateTime.UtcNow);
        }

        using (var unlocked = await SendAsync(HttpMethod.Post, $"/api/users/{userId}/unlock", token))
        {
            Assert.Equal(HttpStatusCode.NoContent, unlocked.StatusCode);
        }

        Assert.True(await SignInAsync(known, email, Password));
    }

    [Fact]
    public async Task KnownBrowser_IsKnownForEveryUserWhoSignedIn_ButForNobodyElse()
    {
        var (_, first) = await factory.CreateUserWithPasswordAsync(Password);
        var (_, second) = await factory.CreateUserWithPasswordAsync(Password);
        var (_, stranger) = await factory.CreateUserWithPasswordAsync(Password);
        using var shared = CreateBrowser();
        using var attacker = CreateBrowser();

        Assert.True(await SignInAsync(shared, first, Password));
        Assert.True(await SignInAsync(shared, second, Password));
        Assert.True(await SignInAsync(attacker, stranger, Password));

        // The attacker's browser is only known for their own account.
        await LockOutAsync(attacker, first);
        await LockOutAsync(attacker, second);

        using var unknown = CreateBrowser();

        Assert.False(await SignInAsync(unknown, first, Password));
        Assert.True(await SignInAsync(shared, first, Password));
        Assert.True(await SignInAsync(shared, second, Password));
    }

    [Fact]
    public async Task KnownBrowser_StillNeedsTheSecondFactor()
    {
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        using var known = CreateBrowser();

        Assert.True(await SignInAsync(known, email, Password));
        await factory.EnrollTotpAsync(userId);

        Assert.False(await SignInAsync(known, email, Password));
    }

    [Fact]
    public async Task RecoverAdministrator_RemovesSecondFactorsAndLockout_AndIssuesAWorkingLink()
    {
        const string NewPassword = "purple-tractor-window-seven";
        var administratorId = await factory.CreateAdministratorAsync();
        await factory.EnrollTotpAsync(administratorId);
        var sessionToken = await factory.CreateSessionAsync(administratorId);
        var email = await GetEmailAsync(administratorId);

        using var browser = CreateBrowser();
        await LockOutAsync(browser, email);

        var (exitCode, output, _) = await RecoverAsync(RecoverAdministratorCommand.Name, email.ToUpperInvariant());

        Assert.Equal(0, exitCode);

        var link = new Uri(output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)[^1]);

        using (var page = await browser.GetAsync(link.PathAndQuery, TestContext.Current.CancellationToken))
        {
            var antiforgeryToken = await ReadAntiforgeryTokenAsync(page);
            using var content = new FormUrlEncodedContent(
            [
                new("Token", Uri.UnescapeDataString(link.Query[(link.Query.IndexOf('=', StringComparison.Ordinal) + 1)..])),
                new("NewPassword", NewPassword),
                new("ConfirmPassword", NewPassword),
                new("__RequestVerificationToken", antiforgeryToken)
            ]);
            using var reset = await browser.PostAsync(PasswordResetLink.PagePath, content, TestContext.Current.CancellationToken);
        }

        Assert.True(await SignInAsync(browser, email, NewPassword));

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var cancellationToken = TestContext.Current.CancellationToken;

        Assert.False(await context.TotpAuthenticators.AnyAsync(authenticator => authenticator.UserId == administratorId, cancellationToken));
        Assert.False(await context.RecoveryCodes.AnyAsync(code => code.UserId == administratorId, cancellationToken));

        var recovered = await context.AuditEvents.SingleAsync(
            auditEvent => auditEvent.Type == AuditEventTypes.System.AdministratorRecovered && auditEvent.TargetId == administratorId.ToString(),
            cancellationToken);

        Assert.Equal("Authenticator app, 10 recovery codes, 0 passkeys removed", recovered.Details);

        using var oldSession = new HttpRequestMessage(HttpMethod.Get, SecurityModel.PagePath);
        oldSession.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}");
        using var client = CreateBrowser();
        using var redirected = await client.SendAsync(oldSession, cancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, redirected.StatusCode);
    }

    [Fact]
    public async Task RecoverAdministrator_OfAnOrdinaryOrUnknownUser_IsRefused()
    {
        var userId = await factory.CreateUserAsync(PermissionNames.Users.Read);
        await factory.EnrollTotpAsync(userId);

        var ordinary = await RecoverAsync(RecoverAdministratorCommand.Name, await GetEmailAsync(userId));
        var unknown = await RecoverAsync(RecoverAdministratorCommand.Name, "nobody@example.com");
        var withoutEmail = await RecoverAsync(RecoverAdministratorCommand.Name);

        Assert.Equal(1, ordinary.ExitCode);
        Assert.Contains("not an administrator", ordinary.Error, StringComparison.Ordinal);
        Assert.Empty(ordinary.Output);
        Assert.Equal(1, unknown.ExitCode);
        Assert.Equal(2, withoutEmail.ExitCode);

        await using var scope = factory.Services.CreateAsyncScope();

        Assert.True(await scope.ServiceProvider.GetRequiredService<AuthoraContext>().TotpAuthenticators
            .AnyAsync(authenticator => authenticator.UserId == userId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void MfaForAdministrators_IsRequiredByDefault()
    {
        Assert.True(new MfaOptions().RequireForAdministrators);
    }

    [Theory]
    [InlineData("123456789012")]
    [InlineData("password1234")]
    [InlineData("PasswordPassword")]
    public void CommonPassword_IsRefused(string password)
    {
        var exception = Assert.Throws<DomainValidationException>(() => PasswordPolicy.ThrowIfInvalid(password));

        Assert.Contains("too common", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UncommonPassword_IsAccepted()
    {
        PasswordPolicy.ThrowIfInvalid(Password);

        // The administrator of appsettings.Development.json.
        PasswordPolicy.ThrowIfInvalid("AuthoraAdmin123!");
    }

    [Fact]
    public async Task CreateUser_WithACommonPassword_IsABadRequest()
    {
        var token = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.Users.Create), [AdminApiScope.Name]);
        using var content = JsonContent.Create(new
        {
            email = $"{Guid.NewGuid():N}@example.com",
            firstName = "Test",
            lastName = "User",
            password = "123456789012"
        });

        using var response = await SendAsync(HttpMethod.Post, "/api/users", token, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private HttpClient CreateBrowser()
    {
        return factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false });
    }

    /// <summary>
    ///     Submits the sign-in form.
    /// </summary>
    /// <returns>Whether the browser got a Session.</returns>
    private static async Task<bool> SignInAsync(HttpClient browser, string email, string password)
    {
        // With a ReturnUrl, the page shows the form also to a signed-in User.
        using var page = await browser.GetAsync($"{SessionAuthenticationHandler.SignInPath}?returnUrl=%2F", TestContext.Current.CancellationToken);
        var antiforgeryToken = await ReadAntiforgeryTokenAsync(page);

        using var content = new FormUrlEncodedContent(
        [
            new("Email", email),
            new("Password", password),
            new("__RequestVerificationToken", antiforgeryToken)
        ]);
        using var response = await browser.PostAsync(SessionAuthenticationHandler.SignInPath, content, TestContext.Current.CancellationToken);

        return response.Headers.TryGetValues("Set-Cookie", out var cookies)
            && cookies.Any(cookie => cookie.StartsWith($"{SessionCookie.Name}=", StringComparison.Ordinal));
    }

    // The cookie is kept by the browser, so only the first page sets it.
    private static async Task<string> ReadAntiforgeryTokenAsync(HttpResponseMessage page)
    {
        const string Field = "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"";
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var value = html[(html.IndexOf(Field, StringComparison.Ordinal) + Field.Length)..];

        return value[..value.IndexOf('"', StringComparison.Ordinal)];
    }

    private static async Task LockOutAsync(HttpClient browser, string email)
    {
        for (var attempt = 0; attempt < MaxFailedAttempts; attempt++)
        {
            Assert.False(await SignInAsync(browser, email, WrongPassword));
        }
    }

    private async Task<(int ExitCode, string Output, string Error)> RecoverAsync(params string[] args)
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();

        var exitCode = await RecoverAdministratorCommand.RunAsync(factory.Services, args, output, error);

        return (exitCode, output.ToString(), error.ToString());
    }

    private async Task<string> GetEmailAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users
            .Where(user => user.Id == userId)
            .Select(user => user.Email)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string accessToken, HttpContent? content = null)
    {
        using var client = CreateBrowser();
        using var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
