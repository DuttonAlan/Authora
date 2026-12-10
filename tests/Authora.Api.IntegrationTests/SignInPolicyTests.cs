// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

using Authora.Api.Authentication;
using Authora.Api.Commands;
using Authora.Api.Pages;
using Authora.Api.Pages.Account;
using Authora.Core.Application.Account;
using Authora.Core.Application.Account.EmailCode;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Domain;
using Authora.Core.Domain.Entities;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the sign-in policy: which ways to sign in are on, codes by email, passkeys alone, the second step for
///     everyone and accounts without a password.
/// </summary>
/// <remarks>
///     The policy applies to the whole server, so every test sets it first. The tests of a class run one after another.
/// </remarks>
public sealed partial class SignInPolicyTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Password = "correct-horse-battery-staple";
    private const string LoginPath = "/account/login";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("pwd", false)]
    [InlineData("email", false)]
    [InlineData("pwd email", false)]
    [InlineData("fed email", false)]
    [InlineData("pwd otp", true)]
    [InlineData("email otp", true)]
    [InlineData("fed sc", true)]
    [InlineData("swk", false)]
    [InlineData("swk mfa", true)]
    public void IsMultiFactor_NeedsTwoRealFactors(string methods, bool expected)
    {
        var list = AuthenticationMethods.Split(methods);

        Assert.Equal(expected, AuthenticationMethods.IsMultiFactor(list));

        if (!AuthenticationMethods.ContainsPasskey(list))
        {
            Assert.Equal(expected, AuthenticationContextClasses.Satisfies(list, AuthenticationContextClasses.MultiFactor));
        }
    }

    [Fact]
    public async Task Update_NeedsThePermission_IsAudited_AndIsReturned()
    {
        await SetPolicyAsync();
        var administrator = await CreateAdministratorTokenAsync();
        var reader = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.SignInPolicy.Read), [AdminApiScope.Name]);

        using var defaults = await SendAsync(reader, HttpMethod.Get, "/api/sign-in-policy");
        var policy = await ReadJsonAsync(defaults);
        Assert.True(policy.GetProperty("passwordEnabled").GetBoolean());
        Assert.False(policy.GetProperty("passkeyEnabled").GetBoolean());

        using var forbidden = await PutPolicyAsync(reader, passkey: true);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var saved = await PutPolicyAsync(administrator, passkey: true, requireMfa: true);
        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);

        using var changed = await SendAsync(reader, HttpMethod.Get, "/api/sign-in-policy");
        policy = await ReadJsonAsync(changed);
        Assert.True(policy.GetProperty("passkeyEnabled").GetBoolean());
        Assert.True(policy.GetProperty("requireMfa").GetBoolean());

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        Assert.True(await context.AuditEvents.AnyAsync(entry => entry.Type == AuditEventTypes.SignInPolicy.Updated, Cancellation));
    }

    [Fact]
    public async Task Update_ThatCannotWorkOrLocksTheCallerOut_IsRefused()
    {
        await SetPolicyAsync();
        var token = await CreateAdministratorTokenAsync();

        using var nothing = await PutPolicyAsync(token, password: false);
        Assert.Equal(HttpStatusCode.BadRequest, nothing.StatusCode);

        using var contradiction = await PutPolicyAsync(token, password: false, passkey: true, afterPassword: true);
        Assert.Equal(HttpStatusCode.BadRequest, contradiction.StatusCode);

        // The caller has neither a passkey nor a verified Email.
        using var passkeyOnly = await PutPolicyAsync(token, password: false, passkey: true);
        Assert.Equal(HttpStatusCode.Conflict, passkeyOnly.StatusCode);

        using var unverified = await PutPolicyAsync(token, afterPassword: true);
        Assert.Equal(HttpStatusCode.Conflict, unverified.StatusCode);

        using var incomplete = await SendAsync(token, HttpMethod.Put, "/api/sign-in-policy", new { passwordEnabled = true });
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);

        factory.EmailSender.IsEnabled = false;

        try
        {
            using var withoutEmail = await PutPolicyAsync(token, emailCode: true);
            Assert.Equal(HttpStatusCode.BadRequest, withoutEmail.StatusCode);
        }
        finally
        {
            factory.EmailSender.IsEnabled = true;
        }
    }

    [Fact]
    public async Task Preview_CountsUsersWhoCouldNotSignIn()
    {
        await SetPolicyAsync();
        var token = await CreateAdministratorTokenAsync();
        var before = await PreviewEmailOnlyAsync(token);

        await factory.CreateUserWithPasswordAsync(Password);
        await CreateVerifiedUserAsync();

        Assert.Equal(before + 1, await PreviewEmailOnlyAsync(token));
    }

    [Fact]
    public async Task PasswordOff_RefusesTheCorrectPassword_AndHidesThePasswordPages()
    {
        await SetPolicyAsync(password: false, emailCode: true);
        var (userId, email) = await CreateVerifiedUserAsync();
        using var browser = CreateBrowser();

        var login = await GetHtmlAsync(browser, LoginPath);
        Assert.DoesNotContain("type=\"password\"", login, StringComparison.Ordinal);
        Assert.Contains("Send code", login, StringComparison.Ordinal);

        using var response = await PostAsync(browser, LoginPath, LoginPath, ("Email", email), ("Password", Password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await GetSessionsAsync(userId));

        using var forgot = await browser.GetAsync("/account/forgot-password", Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, forgot.StatusCode);

        using var reset = await SendAsync(await CreateAdministratorTokenAsync(), HttpMethod.Post, $"/api/users/{userId}/password-reset");
        Assert.Equal(HttpStatusCode.Conflict, reset.StatusCode);
    }

    [Fact]
    public async Task EmailCode_SignsIn_Once_AndOnlyInTheSameBrowser()
    {
        await SetPolicyAsync(emailCode: true);
        var (userId, email) = await CreateVerifiedUserAsync();
        using var browser = CreateBrowser();
        using var other = CreateBrowser();

        var code = await RequestCodeAsync(browser, email);
        await RequestCodeAsync(other, email, count: 2);

        using (var stolen = await EnterCodeAsync(other, code))
        {
            Assert.Contains(EmailCodeModel.WrongCodeMessage, await stolen.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        }

        using (var response = await EnterCodeAsync(browser, $"{code[..3]} {code[3..]}"))
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }

        Assert.Equal("email", Assert.Single(await GetSessionsAsync(userId)).AuthenticationMethod);
        Assert.Contains("Email", await GetHtmlAsync(browser, SecurityModel.PagePath), StringComparison.Ordinal);

        Assert.Contains("Sign in again", await GetHtmlAsync(browser, EmailCodeModel.PagePath), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EmailCode_ForUnknownOrUnverifiedEmail_LooksTheSame_ButSendsNothing()
    {
        await SetPolicyAsync(emailCode: true);
        var (_, unverified) = await factory.CreateUserWithPasswordAsync(Password);
        var (_, verified) = await CreateVerifiedUserAsync();
        var pages = new List<string>();

        foreach (var email in new[] { $"{Guid.NewGuid():N}@example.com", unverified, verified })
        {
            using var browser = CreateBrowser();
            using var response = await PostAsync(browser, LoginPath, $"{LoginPath}?handler=EmailCode", ("Email", email));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            for (var attempt = 0; attempt < EmailSignInCode.MaxAttempts; attempt++)
            {
                using var wrong = await EnterCodeAsync(browser, "not-it");
                pages.Add($"{email != verified}:{attempt}:{AntiforgeryPattern().Replace(await wrong.Content.ReadAsStringAsync(Cancellation), string.Empty)}");
            }
        }

        // The same pages for all three, also once the attempts are used up.
        Assert.Equal(EmailSignInCode.MaxAttempts, pages.Select(page => page[(page.IndexOf(':', StringComparison.Ordinal) + 1)..]).Distinct().Count());
        Assert.Contains("Sign in again", pages[^1], StringComparison.Ordinal);

        Assert.Single(await factory.EmailSender.WaitForAsync(verified));
        Assert.Empty(factory.EmailSender.SentTo(unverified));
    }

    [Fact]
    public async Task EmailCode_StillNeedsTheSecondFactor()
    {
        await SetPolicyAsync(emailCode: true);
        var (userId, email) = await CreateVerifiedUserAsync();
        factory.SecondFactor.Enroll(userId, "123");
        using var browser = CreateBrowser();

        using (var response = await EnterCodeAsync(browser, await RequestCodeAsync(browser, email)))
        {
            Assert.StartsWith(SecondFactorModel.PagePath, response.Headers.Location?.OriginalString, StringComparison.Ordinal);
        }

        Assert.Empty(await GetSessionsAsync(userId));

        using var second = await PostAsync(
            browser, SecondFactorModel.PagePath, SecondFactorModel.PagePath, ("Method", FakeSecondFactor.MethodName), ("Code", "123"));

        Assert.Equal($"email {FakeSecondFactor.MethodName}", Assert.Single(await GetSessionsAsync(userId)).AuthenticationMethod);
    }

    [Fact]
    public async Task EmailCode_LimitPerHour_IsSeparateForAKnownBrowser()
    {
        await SetPolicyAsync(emailCode: true);
        var (_, email) = await CreateVerifiedUserAsync();
        using var known = CreateBrowser();
        var limit = new SignInOptions().MaxEmailCodesPerHour;

        using (await EnterCodeAsync(known, await RequestCodeAsync(known, email)))
        {
        }

        for (var request = 0; request < limit + 2; request++)
        {
            using var stranger = CreateBrowser();
            using var response = await PostAsync(stranger, LoginPath, $"{LoginPath}?handler=EmailCode", ("Email", email));
        }

        // The first code was sent before the browser was known, so it counts for the strangers.
        Assert.Equal(limit, (await factory.EmailSender.WaitForAsync(email, limit)).Count);
        await RequestCodeAsync(known, email, limit + 1);
    }

    [Fact]
    public async Task EmailCode_ConcurrentRequests_DoNotExceedTheLimitPerHour()
    {
        await SetPolicyAsync(emailCode: true);
        var (id, _) = await CreateVerifiedUserAsync();
        var user = await GetUserAsync(id);
        var limit = new SignInOptions().MaxEmailCodesPerHour;

        await Task.WhenAll(Enumerable.Range(0, limit * 3).Select(async _ =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<EmailCodeIssuer>().IssueFirstStepAsync(user, Cancellation);
        }));

        await using var scope = factory.Services.CreateAsyncScope();
        var issued = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().EmailSignInCodes
            .CountAsync(code => code.UserId == id, Cancellation);

        Assert.Equal(limit, issued);
    }

    [Fact]
    public async Task EmailCodeAfterPassword_IsAsked_VerifiesTheEmail_AndIsNoSecondFactor()
    {
        await SetPolicyAsync(afterPassword: true);
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        using var browser = CreateBrowser();

        using (var response = await PostAsync(browser, LoginPath, LoginPath, ("Email", email), ("Password", Password)))
        {
            Assert.StartsWith(EmailCodeModel.PagePath, response.Headers.Location?.OriginalString, StringComparison.Ordinal);
        }

        Assert.Empty(await GetSessionsAsync(userId));

        using (await EnterCodeAsync(browser, ReadCode((await factory.EmailSender.WaitForAsync(email))[0].TextBody)))
        {
        }

        var session = Assert.Single(await GetSessionsAsync(userId));
        Assert.Equal("pwd email", session.AuthenticationMethod);
        Assert.False(AuthenticationMethods.IsMultiFactor(session.AuthenticationMethods));
        Assert.True((await GetUserAsync(userId)).IsEmailVerified);
    }

    [Fact]
    public async Task Passkey_SignsInAlone_AlsoDuringALockout_AndCountsAsMultiFactor()
    {
        await SetPolicyAsync(passkey: true);
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        using var authenticator = new SoftwareAuthenticator { Synced = true };
        await RegisterPasskeyAsync(userId, authenticator);
        Assert.True((await GetPasskeyAsync(userId)).CanSignIn);

        using var browser = CreateBrowser();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await PostAsync(browser, LoginPath, LoginPath, ("Email", email), ("Password", "wrong"));
        }

        using var page = await browser.GetAsync(LoginPath, Cancellation);
        Assert.Equal(SecurityHeadersPageFilter.ScriptContentSecurityPolicy, page.Headers.GetValues("Content-Security-Policy").Single());

        var options = await GetPasskeyOptionsAsync(browser);
        Assert.Equal("required", JsonDocument.Parse(options).RootElement.GetProperty("userVerification").GetString());

        var credential = authenticator.Get(options);
        using (var response = await PostAsync(browser, LoginPath, $"{LoginPath}?handler=Passkey", ("Credential", credential)))
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }

        var session = Assert.Single(await GetSessionsAsync(userId), session => session.AuthenticationMethod != "pwd");
        Assert.Equal("swk mfa", session.AuthenticationMethod);
        Assert.Equal(["swk", "mfa"], AuthenticationMethods.ToAmrClaim(session.AuthenticationMethods));

        using var attacker = CreateBrowser();
        using var replayed = await PostAsync(attacker, LoginPath, $"{LoginPath}?handler=Passkey", ("Credential", credential));
        Assert.Equal(HttpStatusCode.OK, replayed.StatusCode);
    }

    [Fact]
    public async Task Passkey_WithoutUserVerification_OrTurnedOff_DoesNotSignIn()
    {
        await SetPolicyAsync();
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        using var authenticator = new SoftwareAuthenticator();
        await RegisterPasskeyAsync(userId, authenticator);

        // Registered before passkey sign-in was on, so it is not known to work for it.
        Assert.False((await GetPasskeyAsync(userId)).CanSignIn);

        using var browser = CreateBrowser();
        using (var off = await PostAsync(browser, LoginPath, $"{LoginPath}?handler=PasskeyOptions"))
        {
            Assert.Equal(HttpStatusCode.NotFound, off.StatusCode);
        }

        await SetPolicyAsync(passkey: true);

        authenticator.VerifiesUser = false;
        using (var unverified = await PostAsync(browser, LoginPath, $"{LoginPath}?handler=Passkey", ("Credential", authenticator.Get(await GetPasskeyOptionsAsync(browser)))))
        {
            Assert.Contains(LoginModel.PasskeyFailedMessage, WebUtility.HtmlDecode(await unverified.Content.ReadAsStringAsync(Cancellation)), StringComparison.Ordinal);
        }

        authenticator.VerifiesUser = true;
        using (var verified = await PostAsync(browser, LoginPath, $"{LoginPath}?handler=Passkey", ("Credential", authenticator.Get(await GetPasskeyOptionsAsync(browser)))))
        {
            Assert.Equal(HttpStatusCode.Redirect, verified.StatusCode);
        }

        Assert.True((await GetPasskeyAsync(userId)).CanSignIn);
    }

    [Fact]
    public async Task RequireMfa_SendsUsersToSetUpAFactor_AndEndsOlderGrants()
    {
        await SetPolicyAsync();
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        using var http = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = AuthoraApiFactory.BaseAddress,
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        var sessionToken = await factory.CreateSessionAsync(userId);
        var code = await AuthorizationCodeFlow.GetCodeAsync(http, parameters, sessionToken);

        await SetPolicyAsync(requireMfa: true);

        using var exchange = new FormUrlEncodedContent(
        [
            new("grant_type", "authorization_code"),
            new("client_id", clientId.ToString()),
            new("redirect_uri", redirectUri),
            new("code", code),
            new("code_verifier", AuthorizationCodeFlow.CodeVerifier)
        ]);
        using var refused = await http.PostAsync("/oauth/token", exchange, Cancellation);
        Assert.Equal("invalid_grant", (await ReadJsonAsync(refused)).GetProperty("error").GetString());

        using var authorize = await AuthorizationCodeFlow.GetAsync(http, parameters, sessionToken);
        Assert.Contains(AuthenticatorModel.PagePath, authorize.Headers.Location?.OriginalString, StringComparison.Ordinal);

        using var browser = CreateBrowser();
        using var login = await PostAsync(browser, LoginPath, LoginPath, ("Email", email), ("Password", Password));
        Assert.StartsWith(AuthenticatorModel.PagePath, login.Headers.Location?.OriginalString, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LostPasskey_AdministratorResetsAndSendsASetupLink()
    {
        await SetPolicyAsync(password: false, passkey: true);
        var token = await CreateAdministratorTokenAsync();
        var (userId, email) = await factory.CreateUserWithPasswordAsync(Password);
        using var authenticator = new SoftwareAuthenticator();
        await RegisterPasskeyAsync(userId, authenticator);

        Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(token, HttpMethod.Post, $"/api/users/{userId}/invitation"));
        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Delete, $"/api/users/{userId}/mfa"));

        using (var user = await SendAsync(token, HttpMethod.Get, $"/api/users/{userId}"))
        {
            Assert.False((await ReadJsonAsync(user)).GetProperty("hasSignInMethod").GetBoolean());
        }

        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Post, $"/api/users/{userId}/invitation"));

        var link = InvitationPattern().Match(Assert.Single(factory.EmailSender.SentTo(email)).TextBody).Value;
        using var browser = CreateBrowser();
        var path = new Uri(link).PathAndQuery;

        Assert.DoesNotContain("type=\"password\"", await GetHtmlAsync(browser, path), StringComparison.Ordinal);

        var setupToken = Uri.UnescapeDataString(path[(path.IndexOf('=', StringComparison.Ordinal) + 1)..]);
        using (var response = await PostAsync(browser, path, $"{InvitationLink.PagePath}?handler=Continue", (InvitationLink.TokenParameter, setupToken)))
        {
            Assert.Equal(PasskeysModel.PagePath, response.Headers.Location?.OriginalString);
        }

        Assert.Equal("email", Assert.Single(await GetSessionsAsync(userId)).AuthenticationMethod);
        Assert.Contains("data-passkey=\"create\"", await GetHtmlAsync(browser, PasskeysModel.PagePath), StringComparison.Ordinal);

        // The link works once.
        using var again = CreateBrowser();
        Assert.Contains(InvitationModel.InvalidLinkMessage, await GetHtmlAsync(again, path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvitedUser_WithOnlyPasswordsOn_CannotContinueWithoutOne()
    {
        await SetPolicyAsync();
        var token = await CreateAdministratorTokenAsync();
        var email = $"{Guid.NewGuid():N}@example.com";
        using var created = await SendAsync(token, HttpMethod.Post, "/api/users", new { email, firstName = "New", lastName = "User" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var path = new Uri(InvitationPattern().Match(Assert.Single(factory.EmailSender.SentTo(email)).TextBody).Value).PathAndQuery;
        using var browser = CreateBrowser();
        Assert.DoesNotContain("Continue without a password", await GetHtmlAsync(browser, path), StringComparison.Ordinal);

        var setupToken = Uri.UnescapeDataString(path[(path.IndexOf('=', StringComparison.Ordinal) + 1)..]);
        using var response = await PostAsync(browser, path, $"{InvitationLink.PagePath}?handler=Continue", (InvitationLink.TokenParameter, setupToken));

        // The link is not used up.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Choose a password for", await GetHtmlAsync(browser, path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RemovingTheOnlyPasskey_IsRefused_IfItIsTheOnlyWayToSignIn()
    {
        await SetPolicyAsync(password: false, passkey: true);
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        using var authenticator = new SoftwareAuthenticator();
        await RegisterPasskeyAsync(userId, authenticator);
        var passkey = await GetPasskeyAsync(userId);

        using var browser = CreateBrowser(await factory.CreateSessionAsync(userId, authenticationMethods: ["hwk", "mfa"]));
        using (var refused = await PostAsync(browser, PasskeysModel.PagePath, $"{PasskeysModel.PagePath}?handler=Remove", ("PasskeyId", passkey.Id.ToString())))
        {
            Assert.Contains(PasskeysModel.LastSignInMethodMessage, await refused.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        }

        await SetPolicyAsync(passkey: true);
        using var removed = await PostAsync(browser, PasskeysModel.PagePath, $"{PasskeysModel.PagePath}?handler=Remove", ("PasskeyId", passkey.Id.ToString()));
        Assert.Contains("Passkey removed.", await removed.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LastIdentityProvider_CannotBeDisabled_IfItIsTheOnlyWayToSignIn()
    {
        await SetPolicyAsync();
        var token = await CreateAdministratorTokenAsync();
        var (providerId, _) = await factory.CreateIdentityProviderAsync(factory.ExternalProviders.Create());
        await SetPolicyAsync(password: false);

        Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(token, HttpMethod.Post, $"/api/identity-providers/{providerId}/disable"));
        Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(token, HttpMethod.Delete, $"/api/identity-providers/{providerId}"));

        await SetPolicyAsync();
        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Post, $"/api/identity-providers/{providerId}/disable"));
    }

    [Fact]
    public async Task ChangeEmail_WithoutAPassword_NeedsARecentSignInAndTheSecondFactor()
    {
        await SetPolicyAsync(password: false, emailCode: true);
        var (userId, _) = await CreateVerifiedUserAsync();
        var newEmail = $"{Guid.NewGuid():N}@example.com";

        using (var old = CreateBrowser(await factory.CreateSessionAsync(userId, DateTime.UtcNow.AddMinutes(-20), ["email"])))
        using (var response = await PostAsync(old, ChangeEmailModel.PagePath, ChangeEmailModel.PagePath, ("NewEmail", newEmail)))
        {
            Assert.Contains(LoginPath, response.Headers.Location?.OriginalString, StringComparison.Ordinal);
        }

        using var recent = CreateBrowser(await factory.CreateSessionAsync(userId, authenticationMethods: ["email"]));
        factory.SecondFactor.Enroll(userId, "123");

        using (var response = await PostAsync(recent, ChangeEmailModel.PagePath, ChangeEmailModel.PagePath, ("NewEmail", newEmail)))
        {
            Assert.StartsWith(StepUpModel.PagePath, response.Headers.Location?.OriginalString, StringComparison.Ordinal);
        }

        using var complete = CreateBrowser(await factory.CreateSessionAsync(userId, authenticationMethods: ["email", FakeSecondFactor.MethodName]));
        using (await PostAsync(complete, ChangeEmailModel.PagePath, ChangeEmailModel.PagePath, ("NewEmail", newEmail)))
        {
        }

        Assert.Equal(newEmail, (await GetUserAsync(userId)).Email);
    }

    [Fact]
    public async Task RecoverAdministrator_TurnsPasswordsOnAgain()
    {
        await SetPolicyAsync(password: false, passkey: true);
        var administrator = await GetUserAsync(await factory.CreateAdministratorAsync());

        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var exitCode = await RecoverAdministratorCommand.RunAsync(factory.Services, [RecoverAdministratorCommand.Name, administrator.Email], output, error);

        Assert.Equal(0, exitCode);
        Assert.Contains("turned on for all users", output.ToString(), StringComparison.Ordinal);

        await using var scope = factory.Services.CreateAsyncScope();
        var policy = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().SignInPolicies.AsNoTracking().SingleAsync(Cancellation);
        Assert.True(policy.PasswordEnabled);
        Assert.True(policy.PasskeyEnabled);
    }

    private HttpClient CreateBrowser(string? sessionToken = null)
    {
        var browser = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = AuthoraApiFactory.BaseAddress,
            AllowAutoRedirect = false,
            HandleCookies = sessionToken is null
        });

        if (sessionToken is not null)
        {
            browser.DefaultRequestHeaders.Add("X-Test-Session", sessionToken);
        }

        return browser;
    }

    private static async Task<string> GetHtmlAsync(HttpClient browser, string path)
    {
        using var response = await GetAsync(browser, path);

        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Cancellation));
    }

    // A browser with a given Session has no cookie container, so its cookies are sent here.
    private static async Task<HttpResponseMessage> GetAsync(HttpClient browser, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        if (browser.DefaultRequestHeaders.TryGetValues("X-Test-Session", out var session))
        {
            request.Headers.Add("Cookie", $"{SessionCookie.Name}={session.Single()}");
        }

        return await browser.SendAsync(request, Cancellation);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string page, string path, params (string Name, string Value)[] fields)
    {
        using var form = await GetAsync(browser, page);
        var html = await form.Content.ReadAsStringAsync(Cancellation);
        var antiforgery = AntiforgeryPattern().Match(html).Groups["token"].Value;

        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new FormUrlEncodedContent(
                fields.Select(field => new KeyValuePair<string, string>(field.Name, field.Value)).Append(new("__RequestVerificationToken", antiforgery)))
        };

        if (browser.DefaultRequestHeaders.TryGetValues("X-Test-Session", out var session))
        {
            var cookie = form.Headers.GetValues("Set-Cookie").First(value => value.Contains("ntiforgery", StringComparison.Ordinal)).Split(';')[0];
            request.Headers.Add("Cookie", $"{SessionCookie.Name}={session.Single()}; {cookie}");
        }

        return await browser.SendAsync(request, Cancellation);
    }

    private async Task<string> RequestCodeAsync(HttpClient browser, string email, int count = 1)
    {
        using var response = await PostAsync(browser, $"{LoginPath}?returnUrl=%2F", $"{LoginPath}?handler=EmailCode", ("Email", email));

        Assert.StartsWith(EmailCodeModel.PagePath, response.Headers.Location?.OriginalString, StringComparison.Ordinal);

        return ReadCode((await factory.EmailSender.WaitForAsync(email, count))[count - 1].TextBody);
    }

    private static Task<HttpResponseMessage> EnterCodeAsync(HttpClient browser, string code)
        => PostAsync(browser, EmailCodeModel.PagePath, EmailCodeModel.PagePath, ("Code", code));

    private static string ReadCode(string text)
    {
        var match = CodePattern().Match(text);
        Assert.True(match.Success, "The email contains no code.");

        return match.Groups["code"].Value;
    }

    private static async Task<string> GetPasskeyOptionsAsync(HttpClient browser)
    {
        using var response = await PostAsync(browser, $"{LoginPath}?returnUrl=%2F", $"{LoginPath}?handler=PasskeyOptions");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync(Cancellation);
    }

    private async Task RegisterPasskeyAsync(Guid userId, SoftwareAuthenticator authenticator)
    {
        using var browser = CreateBrowser(await factory.CreateSessionAsync(userId));
        using var options = await PostAsync(browser, PasskeysModel.PagePath, $"{PasskeysModel.PagePath}?handler=RegistrationOptions");
        Assert.Equal(HttpStatusCode.OK, options.StatusCode);

        using var response = await PostAsync(
            browser,
            PasskeysModel.PagePath,
            $"{PasskeysModel.PagePath}?handler=Register",
            ("Name", "Phone"),
            ("Credential", authenticator.Create(await options.Content.ReadAsStringAsync(Cancellation))));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task SetPolicyAsync(
        bool password = true,
        bool emailCode = false,
        bool passkey = false,
        bool requireMfa = false,
        bool afterPassword = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var policy = await context.SignInPolicies.SingleOrDefaultAsync(Cancellation) ?? context.Add(SignInPolicy.CreateDefault()).Entity;

        policy.Update(password, emailCode, passkey, requireMfa, afterPassword);
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<(Guid Id, string Email)> CreateVerifiedUserAsync()
    {
        var (id, email) = await factory.CreateUserWithPasswordAsync(Password);

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        (await context.Users.SingleAsync(user => user.Id == id, Cancellation)).MarkEmailVerified(DateTime.UtcNow);
        await context.SaveChangesAsync(Cancellation);

        return (id, email);
    }

    private async Task<User> GetUserAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users.AsNoTracking().SingleAsync(user => user.Id == userId, Cancellation);
    }

    private async Task<Passkey> GetPasskeyAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Passkeys.AsNoTracking().SingleAsync(passkey => passkey.UserId == userId, Cancellation);
    }

    private async Task<List<Session>> GetSessionsAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Sessions.AsNoTracking()
            .Where(session => session.UserId == userId && session.RevokedAt == null)
            .ToListAsync(Cancellation);
    }

    private async Task<string> CreateAdministratorTokenAsync()
        => await factory.IssueAccessTokenAsync(await factory.CreateAdministratorAsync(), [AdminApiScope.Name]);

    private Task<HttpResponseMessage> PutPolicyAsync(
        string token,
        bool password = true,
        bool emailCode = false,
        bool passkey = false,
        bool requireMfa = false,
        bool afterPassword = false)
        => SendAsync(token, HttpMethod.Put, "/api/sign-in-policy", Body(password, emailCode, passkey, requireMfa, afterPassword));

    private async Task<int> PreviewEmailOnlyAsync(string token)
    {
        using var response = await SendAsync(token, HttpMethod.Post, "/api/sign-in-policy/preview", Body(false, true, false, false, false));

        return (await ReadJsonAsync(response)).GetProperty("usersWithoutSignIn").GetInt32();
    }

    private static object Body(bool password, bool emailCode, bool passkey, bool requireMfa, bool afterPassword) => new
    {
        passwordEnabled = password,
        emailCodeEnabled = emailCode,
        passkeyEnabled = passkey,
        requireMfa,
        emailCodeAfterPassword = afterPassword
    };

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null)
    {
        using var client = CreateBrowser();
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.SendAsync(request, Cancellation);
    }

    private async Task<HttpStatusCode> SendForStatusAsync(string token, HttpMethod method, string path)
    {
        using var response = await SendAsync(token, method, path);

        return response.StatusCode;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
        => await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"(?<token>[^\"]+)\"")]
    private static partial Regex AntiforgeryPattern();

    [GeneratedRegex(@"^(?<code>\d{6})\r?$", RegexOptions.Multiline)]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"https://\S+/account/invitation\?\S+")]
    private static partial Regex InvitationPattern();
}
