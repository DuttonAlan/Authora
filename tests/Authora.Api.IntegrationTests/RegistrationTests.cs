// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

using Authora.Api.Authentication;
using Authora.Api.Pages.Account;
using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Email;
using Authora.Core.Application.Registration;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks self-registration: the registration policy and its endpoints, the registration and confirmation pages,
///     that they do not reveal which addresses have an account, approval by an administrator, and the limits.
/// </summary>
/// <remarks>
///     The policies apply to the whole server, so every test sets them first. The tests of a class run one after another.
/// </remarks>
public sealed partial class RegistrationTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Password = "correct-horse-battery-staple";

    private const string LoginPath = "/account/login";

    private const string ConfirmSubject = "Confirm your email address to create your account";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RegistrationOff_HidesTheLink_AndBothPagesAreNotFound()
    {
        await SetPoliciesAsync(enabled: false);
        using var browser = CreateBrowser();

        Assert.DoesNotContain(RegistrationLink.RegisterPath, await GetHtmlAsync(browser, LoginPath), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(browser, RegistrationLink.RegisterPath));
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(browser, ConfirmPath("anything")));
    }

    [Fact]
    public async Task RegistrationOn_WithoutEmailDelivery_IsNotOffered()
    {
        await SetPoliciesAsync(enabled: true);
        using var browser = CreateBrowser();

        factory.EmailSender.IsEnabled = false;

        try
        {
            Assert.DoesNotContain(RegistrationLink.RegisterPath, await GetHtmlAsync(browser, LoginPath), StringComparison.Ordinal);
            Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(browser, RegistrationLink.RegisterPath));
            Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(browser, ConfirmPath("anything")));
        }
        finally
        {
            factory.EmailSender.IsEnabled = true;
        }

        Assert.Contains($"href=\"{RegistrationLink.RegisterPath}\"", await GetHtmlAsync(browser, LoginPath), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync(browser, RegistrationLink.RegisterPath));
    }

    [Fact]
    public async Task Update_WithoutEmailDelivery_IsRefused()
    {
        await SetPoliciesAsync(enabled: false);
        var token = await CreateAdministratorTokenAsync();

        factory.EmailSender.IsEnabled = false;

        try
        {
            using var refused = await PutPolicyAsync(token, enabled: true, requireApproval: false);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

            // Only turning it on needs email.
            using var allowed = await PutPolicyAsync(token, enabled: false, requireApproval: true);
            Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);

            using var get = await SendAsync(token, HttpMethod.Get, "/api/registration-policy");
            var policy = await get.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

            Assert.False(policy.GetProperty("enabled").GetBoolean());
            Assert.True(policy.GetProperty("requireApproval").GetBoolean());
            Assert.False(policy.GetProperty("emailEnabled").GetBoolean());
        }
        finally
        {
            factory.EmailSender.IsEnabled = true;
        }
    }

    [Fact]
    public async Task Update_RecordsTheChange_AndSkipsAnUnchangedPolicy()
    {
        await SetPoliciesAsync(enabled: false);
        var token = await CreateAdministratorTokenAsync();
        var before = await CountEventsAsync(AuditEventTypes.Registration.PolicyUpdated);

        using (var changed = await PutPolicyAsync(token, enabled: true, requireApproval: false))
        {
            Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        }

        using (var unchanged = await PutPolicyAsync(token, enabled: true, requireApproval: false))
        {
            Assert.Equal(HttpStatusCode.NoContent, unchanged.StatusCode);
        }

        using (var incomplete = await SendAsync(token, HttpMethod.Put, "/api/registration-policy", new { enabled = true }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var events = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents.AsNoTracking()
            .Where(entry => entry.Type == AuditEventTypes.Registration.PolicyUpdated)
            .OrderBy(entry => entry.OccurredAt)
            .ToListAsync(Cancellation);

        Assert.Equal(before + 1, events.Count);
        Assert.Equal("Registration on, approval by an administrator off", events[^1].Details);
        Assert.Equal(AuditTargetTypes.RegistrationPolicy, events[^1].TargetType);
        Assert.Equal(RegistrationPolicy.SingletonId.ToString(), events[^1].TargetId);
    }

    [Fact]
    public async Task Endpoints_NeedTheirPermissions()
    {
        await SetPoliciesAsync(enabled: false);

        var nobody = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.Users.Read), [AdminApiScope.Name]);
        var reader = await factory.IssueAccessTokenAsync(await factory.CreateUserAsync(PermissionNames.Registration.Read), [AdminApiScope.Name]);
        var updater = await factory.IssueAccessTokenAsync(
            await factory.CreateUserAsync(PermissionNames.Registration.Read, PermissionNames.Registration.Update),
            [AdminApiScope.Name]);

        Assert.Equal(HttpStatusCode.Forbidden, await SendForStatusAsync(nobody, HttpMethod.Get, "/api/registration-policy"));
        Assert.Equal(HttpStatusCode.OK, await SendForStatusAsync(reader, HttpMethod.Get, "/api/registration-policy"));

        using (var notAllowed = await PutPolicyAsync(reader, enabled: true, requireApproval: true))
        {
            Assert.Equal(HttpStatusCode.Forbidden, notAllowed.StatusCode);
        }

        using (var allowed = await PutPolicyAsync(updater, enabled: true, requireApproval: true))
        {
            Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        }

        // Approving is managing access.
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);

        Assert.Equal(HttpStatusCode.Forbidden, await SendForStatusAsync(reader, HttpMethod.Post, $"/api/users/{userId}/approve"));
    }

    [Fact]
    public async Task Request_AnswersTheSame_ForANewAndAnExistingEmail_AndAuditsNothing()
    {
        await SetPoliciesAsync(enabled: true);
        var (existingId, existing) = await factory.CreateUserWithPasswordAsync(Password);
        var unknown = NewEmail();
        var eventsBefore = await CountEventsAsync();

        using var browser = CreateBrowser();
        var (newStatus, newHtml) = await RegisterAsync(browser, unknown);
        var (existingStatus, existingHtml) = await RegisterAsync(browser, existing);

        Assert.Equal(HttpStatusCode.OK, newStatus);
        Assert.Equal(newStatus, existingStatus);
        Assert.Contains(RegisterModel.SentMessage, newHtml, StringComparison.Ordinal);
        Assert.Equal(WithoutAntiforgery(newHtml), WithoutAntiforgery(existingHtml));

        var link = Assert.Single(await factory.EmailSender.WaitForAsync(unknown));
        var notice = Assert.Single(await factory.EmailSender.WaitForAsync(existing));

        Assert.Equal(ConfirmSubject, link.Subject);
        Assert.Contains(RegistrationLink.PagePath, link.TextBody, StringComparison.Ordinal);
        Assert.Equal("You already have an account", notice.Subject);
        Assert.DoesNotContain(RegistrationLink.PagePath, notice.TextBody, StringComparison.Ordinal);
        Assert.Contains(RegistrationLink.ForgotPasswordPath, notice.TextBody, StringComparison.Ordinal);

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        Assert.Equal(1, await context.PendingRegistrations.CountAsync(request => request.NormalizedEmail == User.Normalize(unknown), Cancellation));
        Assert.Equal(0, await context.PendingRegistrations.CountAsync(request => request.NormalizedEmail == User.Normalize(existing), Cancellation));
        Assert.False(await context.Users.AnyAsync(user => user.NormalizedEmail == User.Normalize(unknown), Cancellation));
        Assert.Equal(UserState.Active, (await context.Users.AsNoTracking().SingleAsync(user => user.Id == existingId, Cancellation)).State);

        // Anyone can send these, so they are only logged.
        Assert.Equal(eventsBefore, await CountEventsAsync());
    }

    [Fact]
    public async Task Request_WithInvalidInput_ShowsTheError_AndQueuesNothing()
    {
        await SetPoliciesAsync(enabled: true);
        using var browser = CreateBrowser();

        var (status, html) = await RegisterAsync(browser, "not-an-email");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Email is not valid.", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
        Assert.DoesNotContain(RegisterModel.SentMessage, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FullFlow_WithPassword_StartedAtAuthorize_SignsIn_AndReturnsToTheClient()
    {
        await SetPoliciesAsync(enabled: true);
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var email = NewEmail();
        using var browser = CreateBrowser();

        string returnUrl;

        using (var authorize = await browser.GetAsync(
            QueryHelpers.AddQueryString("/oauth/authorize", AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid")),
            Cancellation))
        {
            var location = authorize.Headers.Location!.OriginalString;

            Assert.StartsWith(SessionAuthenticationHandler.SignInPath, location, StringComparison.Ordinal);

            returnUrl = QueryHelpers.ParseQuery(new Uri(AuthoraApiFactory.BaseAddress, location).Query)["returnUrl"].Single()!;
        }

        var loginHtml = await GetHtmlAsync(browser, $"{LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}");

        Assert.Contains($"{RegistrationLink.RegisterPath}?returnUrl={Uri.EscapeDataString(returnUrl)}", WebUtility.HtmlDecode(loginHtml), StringComparison.Ordinal);

        var (status, _) = await RegisterAsync(browser, email, returnUrl);
        Assert.Equal(HttpStatusCode.OK, status);

        var token = ReadToken(Assert.Single(await factory.EmailSender.WaitForAsync(email)));

        // Opening the link does not use it up.
        Assert.Contains("Choose a password for", await GetHtmlAsync(browser, ConfirmPath(token)), StringComparison.Ordinal);
        Assert.Contains("Choose a password for", await GetHtmlAsync(browser, ConfirmPath(token)), StringComparison.Ordinal);

        using (var confirmed = await ConfirmAsync(browser, token, Password))
        {
            Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);
            Assert.Equal(returnUrl, confirmed.Headers.Location?.OriginalString);
        }

        var user = await GetUserByEmailAsync(email);

        Assert.Equal(UserState.Active, user.State);
        Assert.True(user.IsEmailVerified);
        Assert.True(user.HasPassword);
        Assert.NotNull(user.LastLoginAt);
        Assert.Single(await GetSessionsAsync(user.Id));

        // The browser is signed in, so the authorization request continues to the consent screen.
        using (var resumed = await browser.GetAsync(returnUrl, Cancellation))
        {
            Assert.False(
                resumed.Headers.Location?.OriginalString.StartsWith(SessionAuthenticationHandler.SignInPath, StringComparison.Ordinal) ?? false,
                "The authorization request asked to sign in again.");
        }

        var registered = Assert.Single(await GetEventsAsync(AuditEventTypes.Users.Registered, user.Id));

        Assert.Equal(user.Id, registered.ActorUserId);
        Assert.Equal("Active, with a password", registered.Details);
        Assert.DoesNotContain(token, registered.Details ?? string.Empty, StringComparison.Ordinal);

        // The password works for the next sign-in.
        using var other = CreateBrowser();
        using var signIn = await PostFormAsync(other, LoginPath, LoginPath, ("Email", email), ("Password", Password), ("ReturnUrl", "/account"));

        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
    }

    [Fact]
    public async Task PasswordsOff_ConfirmsWithoutPassword_ThenSignsInWithACode()
    {
        await SetPoliciesAsync(enabled: true, password: false, emailCode: true);

        try
        {
            var email = NewEmail();
            using var browser = CreateBrowser();

            await RegisterAsync(browser, email);

            var token = ReadToken(Assert.Single(await factory.EmailSender.WaitForAsync(email)));
            var page = await GetHtmlAsync(browser, ConfirmPath(token));

            Assert.Contains("You sign in without a password", page, StringComparison.Ordinal);
            Assert.DoesNotContain("name=\"NewPassword\"", page, StringComparison.Ordinal);

            using (var confirmed = await ConfirmAsync(browser, token, password: null))
            {
                Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);
                Assert.Equal(AccountModel.PagePath, confirmed.Headers.Location?.OriginalString);
            }

            var user = await GetUserByEmailAsync(email);

            Assert.False(user.HasPassword);
            Assert.True(user.IsEmailVerified);
            Assert.Equal("Active, without a password", Assert.Single(await GetEventsAsync(AuditEventTypes.Users.Registered, user.Id)).Details);

            // Signs in again with a code sent to the verified address.
            using var other = CreateBrowser();
            using (var requested = await PostFormAsync(other, LoginPath, $"{LoginPath}?handler=EmailCode", ("Email", email), ("ReturnUrl", "/account")))
            {
                Assert.StartsWith(EmailCodeModel.PagePath, requested.Headers.Location?.OriginalString, StringComparison.Ordinal);
            }

            var code = CodePattern().Match((await factory.EmailSender.WaitForAsync(email, 2))[1].TextBody).Groups["code"].Value;

            using var entered = await PostFormAsync(other, EmailCodeModel.PagePath, EmailCodeModel.PagePath, ("Code", code));

            Assert.Equal(HttpStatusCode.Redirect, entered.StatusCode);
            Assert.Equal(2, (await GetSessionsAsync(user.Id)).Count);
        }
        finally
        {
            await SetPoliciesAsync(enabled: false);
        }
    }

    [Fact]
    public async Task UnknownExpiredAndUsedLinks_AreRefused()
    {
        await SetPoliciesAsync(enabled: true);
        using var browser = CreateBrowser();

        // Unknown.
        var unknown = await GetHtmlAsync(browser, ConfirmPath("unknown-token"));

        Assert.Contains(RegisterConfirmModel.InvalidLinkMessage, WebUtility.HtmlDecode(unknown), StringComparison.Ordinal);
        Assert.DoesNotContain("Create account", unknown, StringComparison.Ordinal);

        // Expired.
        var expiredEmail = NewEmail();
        var expiredToken = await AddRequestAsync(expiredEmail, DateTime.UtcNow.AddHours(-2), TimeSpan.FromHours(1));

        Assert.Contains(RegisterConfirmModel.InvalidLinkMessage, WebUtility.HtmlDecode(await GetHtmlAsync(browser, ConfirmPath(expiredToken))), StringComparison.Ordinal);

        using (var expired = await ConfirmWithFormOfAsync(browser, RegistrationLink.RegisterPath, expiredToken, Password))
        {
            Assert.Equal(HttpStatusCode.OK, expired.StatusCode);
            Assert.Contains(RegisterConfirmModel.InvalidLinkMessage, WebUtility.HtmlDecode(await expired.Content.ReadAsStringAsync(Cancellation)), StringComparison.Ordinal);
        }

        Assert.False(await UserExistsAsync(expiredEmail));

        // Used.
        var email = NewEmail();
        await RegisterAsync(browser, email);
        var token = ReadToken(Assert.Single(await factory.EmailSender.WaitForAsync(email)));

        using (var first = await ConfirmAsync(browser, token, Password))
        {
            Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        }

        Assert.Contains(RegisterConfirmModel.InvalidLinkMessage, WebUtility.HtmlDecode(await GetHtmlAsync(browser, ConfirmPath(token))), StringComparison.Ordinal);

        using (var again = await ConfirmWithFormOfAsync(browser, RegistrationLink.RegisterPath, token, Password))
        {
            Assert.Contains(RegisterConfirmModel.InvalidLinkMessage, WebUtility.HtmlDecode(await again.Content.ReadAsStringAsync(Cancellation)), StringComparison.Ordinal);
        }

        await using var scope = factory.Services.CreateAsyncScope();

        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users
            .CountAsync(user => user.NormalizedEmail == User.Normalize(email), Cancellation));
    }

    [Fact]
    public async Task InvalidPassword_KeepsTheLinkWorking()
    {
        await SetPoliciesAsync(enabled: true);
        var email = NewEmail();
        var token = await AddRequestAsync(email, DateTime.UtcNow, TimeSpan.FromHours(1));
        using var browser = CreateBrowser();

        using (var tooShort = await ConfirmAsync(browser, token, "short"))
        {
            Assert.Equal(HttpStatusCode.OK, tooShort.StatusCode);
            Assert.Contains("Choose a password for", await tooShort.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        }

        Assert.False(await UserExistsAsync(email));

        using var confirmed = await ConfirmAsync(browser, token, Password);

        Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);
        Assert.True(await UserExistsAsync(email));
    }

    [Fact]
    public async Task ConcurrentConfirmations_ForTheSameEmail_CreateOneUser()
    {
        await SetPoliciesAsync(enabled: true);
        var email = NewEmail();
        var tokens = new[]
        {
            await AddRequestAsync(email, DateTime.UtcNow, TimeSpan.FromHours(1)),
            await AddRequestAsync(email, DateTime.UtcNow, TimeSpan.FromHours(1)),
            await AddRequestAsync(email, DateTime.UtcNow, TimeSpan.FromHours(1))
        };

        var browsers = tokens.Select(_ => CreateBrowser()).ToArray();

        try
        {
            // The forms are loaded first, so the submissions race each other.
            var antiforgery = new List<string>();

            for (var index = 0; index < tokens.Length; index++)
            {
                antiforgery.Add(ReadAntiforgery(await GetHtmlAsync(browsers[index], ConfirmPath(tokens[index]))));
            }

            var responses = await Task.WhenAll(tokens.Select((token, index) =>
                PostAsync(browsers[index], RegistrationLink.PagePath, antiforgery[index], (RegistrationLink.TokenParameter, token), ("NewPassword", Password), ("ConfirmPassword", Password))));

            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Redirect);

            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
        finally
        {
            foreach (var browser in browsers)
            {
                browser.Dispose();
            }
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        Assert.Equal(1, await context.Users.CountAsync(user => user.NormalizedEmail == User.Normalize(email), Cancellation));
        Assert.Equal(0, await context.PendingRegistrations.CountAsync(request => request.NormalizedEmail == User.Normalize(email), Cancellation));
    }

    [Fact]
    public async Task Confirm_ForAnEmailTakenMeanwhile_CreatesNothing()
    {
        await SetPoliciesAsync(enabled: true);
        var (_, email) = await factory.CreateUserWithPasswordAsync(Password);
        var token = await AddRequestAsync(email, DateTime.UtcNow, TimeSpan.FromHours(1));
        using var browser = CreateBrowser();

        using var response = await ConfirmAsync(browser, token, Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(RegisterConfirmModel.AlreadyRegisteredMessage, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(Cancellation)), StringComparison.Ordinal);

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        Assert.Equal(1, await context.Users.CountAsync(user => user.NormalizedEmail == User.Normalize(email), Cancellation));
        Assert.Equal(0, await context.PendingRegistrations.CountAsync(request => request.NormalizedEmail == User.Normalize(email), Cancellation));
    }

    [Fact]
    public async Task Approval_LeavesTheUserWaiting_AndRefusesSignIn_UntilApproved()
    {
        await SetPoliciesAsync(enabled: true, requireApproval: true);
        var email = NewEmail();
        using var browser = CreateBrowser();

        await RegisterAsync(browser, email);
        var token = ReadToken(Assert.Single(await factory.EmailSender.WaitForAsync(email)));

        using (var confirmed = await ConfirmAsync(browser, token, Password))
        {
            Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
            Assert.Contains(RegisterConfirmModel.PendingApprovalMessage, await confirmed.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        }

        var user = await GetUserByEmailAsync(email);

        Assert.Equal(UserState.PendingApproval, user.State);
        Assert.False(user.CanSignIn);
        Assert.False(user.IsInvitationPending);
        Assert.Empty(await GetSessionsAsync(user.Id));
        Assert.Equal("Waiting for approval, with a password", Assert.Single(await GetEventsAsync(AuditEventTypes.Users.Registered, user.Id)).Details);

        // The same answer as for a wrong password.
        using (var refused = await SignInAsync(email))
        {
            Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
            Assert.Contains(LoginModel.InvalidCredentialsMessage, WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync(Cancellation)), StringComparison.Ordinal);
        }

        var admin = await CreateAdministratorTokenAsync();

        using (var waiting = await SendAsync(admin, HttpMethod.Get, "/api/users?state=PendingApproval&pageSize=100"))
        {
            var list = await waiting.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

            Assert.Contains(list.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == user.Id);
            Assert.All(list.GetProperty("items").EnumerateArray(), item => Assert.Equal("PendingApproval", item.GetProperty("state").GetString()));
        }

        // An approval is never recorded as an activation, also not by deactivating and then activating.
        Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/activate"));
        Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/deactivate"));
        Assert.Equal(UserState.PendingApproval, (await GetUserByEmailAsync(email)).State);
        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/approve"));
        Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/approve"));

        Assert.Equal(UserState.Active, (await GetUserByEmailAsync(email)).State);
        Assert.Single(await GetEventsAsync(AuditEventTypes.Users.Approved, user.Id));
        Assert.Empty(await GetEventsAsync(AuditEventTypes.Users.Activated, user.Id));
        Assert.Equal("Your account was approved", (await factory.EmailSender.WaitForAsync(email, 2))[1].Subject);

        using var signedIn = await SignInAsync(email);

        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
    }

    [Fact]
    public async Task Approval_WithPasswordsOff_DoesNotShowTheUserAsInvited()
    {
        await SetPoliciesAsync(enabled: true, requireApproval: true, password: false, emailCode: true);

        try
        {
            var email = NewEmail();
            using var browser = CreateBrowser();

            await RegisterAsync(browser, email);
            var token = ReadToken(Assert.Single(await factory.EmailSender.WaitForAsync(email)));

            using (var confirmed = await ConfirmAsync(browser, token, password: null))
            {
                Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
            }

            var user = await GetUserByEmailAsync(email);
            var admin = await CreateAdministratorTokenAsync();

            Assert.True(user.IsSelfRegistered);
            Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/approve"));

            // No password and no sign-in yet, like an invited User, but nobody invited them.
            using (var details = await SendAsync(admin, HttpMethod.Get, $"/api/users/{user.Id}"))
            {
                var body = await details.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

                Assert.Equal("Active", body.GetProperty("state").GetString());
                Assert.False(body.GetProperty("hasPassword").GetBoolean());
                Assert.False(body.GetProperty("invitationPending").GetBoolean());
            }

            Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/invitation"));
        }
        finally
        {
            await SetPoliciesAsync(enabled: false);
        }
    }

    [Fact]
    public async Task Approve_RefusesAUserWhoDoesNotWait()
    {
        await SetPoliciesAsync(enabled: false);
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        var admin = await CreateAdministratorTokenAsync();

        Assert.Equal(HttpStatusCode.Conflict, await SendForStatusAsync(admin, HttpMethod.Post, $"/api/users/{userId}/approve"));
        Assert.Equal(HttpStatusCode.NotFound, await SendForStatusAsync(admin, HttpMethod.Post, $"/api/users/{Guid.NewGuid()}/approve"));
    }

    [Fact]
    public async Task Request_SendsAtMostTheConfiguredEmailsPerHour()
    {
        await SetPoliciesAsync(enabled: true);
        var email = NewEmail();
        var other = NewEmail();
        using var browser = CreateBrowser();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            await RegisterAsync(browser, email);
        }

        await RegisterAsync(browser, other);

        // The queue handles the requests in order, so once the last one is sent, the others were handled.
        await factory.EmailSender.WaitForAsync(other);

        Assert.Equal(3, factory.EmailSender.SentTo(email).Count);
    }

    [Fact]
    public async Task Request_IsRateLimitedPerIpAddress()
    {
        await SetPoliciesAsync(enabled: true);
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("Authora:RateLimiting:RegistrationPermitsPerMinute", "1"));
        using var browser = limited.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = AuthoraApiFactory.BaseAddress,
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var (first, _) = await RegisterAsync(browser, NewEmail());
        var (second, _) = await RegisterAsync(browser, NewEmail());

        Assert.Equal(HttpStatusCode.OK, first);
        Assert.Equal(HttpStatusCode.TooManyRequests, second);
    }

    [Fact]
    public void Link_EscapesTheToken()
    {
        var link = RegistrationLink.Create("https://auth.example.com/base", "a+b/c");

        Assert.Equal("https://auth.example.com/base/account/register/confirm?token=a%2Bb%2Fc", link.AbsoluteUri);
    }

    private HttpClient CreateBrowser()
    {
        return factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = AuthoraApiFactory.BaseAddress,
            AllowAutoRedirect = false,
            HandleCookies = true
        });
    }

    private async Task SetPoliciesAsync(bool enabled, bool requireApproval = false, bool password = true, bool emailCode = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var registration = await context.RegistrationPolicies.SingleOrDefaultAsync(Cancellation)
            ?? context.Add(RegistrationPolicy.CreateDefault()).Entity;
        registration.Update(enabled, requireApproval);

        var signIn = await context.SignInPolicies.SingleOrDefaultAsync(Cancellation) ?? context.Add(SignInPolicy.CreateDefault()).Entity;
        signIn.Update(password, emailCode, passkeyEnabled: false, requireMfa: false, emailCodeAfterPassword: false);

        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<string> AddRequestAsync(string email, DateTime createdAt, TimeSpan lifetime)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var token = scope.ServiceProvider.GetRequiredService<ISecretGenerator>().Generate();
        var hash = scope.ServiceProvider.GetRequiredService<ISecretHasher>().Hash(token);

        context.PendingRegistrations.Add(PendingRegistration.Create(hash, email, "Ada", "Lovelace", returnUrl: null, createdAt, lifetime));
        await context.SaveChangesAsync(Cancellation);

        return token;
    }

    private async Task<(HttpStatusCode Status, string Html)> RegisterAsync(HttpClient browser, string email, string? returnUrl = null)
    {
        var page = returnUrl is null ? RegistrationLink.RegisterPath : $"{RegistrationLink.RegisterPath}?returnUrl={Uri.EscapeDataString(returnUrl)}";

        using var response = await PostFormAsync(
            browser,
            page,
            RegistrationLink.RegisterPath,
            ("Email", email),
            ("FirstName", "Ada"),
            ("LastName", "Lovelace"),
            ("ReturnUrl", returnUrl ?? string.Empty));

        return (response.StatusCode, await response.Content.ReadAsStringAsync(Cancellation));
    }

    private Task<HttpResponseMessage> ConfirmAsync(HttpClient browser, string token, string? password)
        => ConfirmWithFormOfAsync(browser, ConfirmPath(token), token, password);

    // Submits the confirmation with the antiforgery token of a page, which need not show the form.
    private async Task<HttpResponseMessage> ConfirmWithFormOfAsync(HttpClient browser, string page, string token, string? password)
    {
        var fields = new List<(string, string)> { (RegistrationLink.TokenParameter, token) };

        if (password is not null)
        {
            fields.Add(("NewPassword", password));
            fields.Add(("ConfirmPassword", password));
        }

        return await PostFormAsync(browser, page, RegistrationLink.PagePath, [.. fields]);
    }

    private async Task<HttpResponseMessage> SignInAsync(string email)
    {
        using var browser = CreateBrowser();

        return await PostFormAsync(browser, LoginPath, LoginPath, ("Email", email), ("Password", Password), ("ReturnUrl", "/account"));
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient browser, string page, string path, params (string Name, string Value)[] fields)
    {
        var antiforgery = ReadAntiforgery(await GetHtmlAsync(browser, page));

        return await PostAsync(browser, path, antiforgery, fields);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string path, string antiforgery, params (string Name, string Value)[] fields)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new FormUrlEncodedContent(
                fields.Select(field => new KeyValuePair<string, string>(field.Name, field.Value)).Append(new("__RequestVerificationToken", antiforgery)))
        };

        return await browser.SendAsync(request, Cancellation);
    }

    private static string ReadAntiforgery(string html)
    {
        var match = AntiforgeryPattern().Match(html);
        Assert.True(match.Success, "The page has no form.");

        return match.Groups["token"].Value;
    }

    private static async Task<string> GetHtmlAsync(HttpClient browser, string path)
    {
        using var response = await browser.GetAsync(path, Cancellation);

        return await response.Content.ReadAsStringAsync(Cancellation);
    }

    private static async Task<HttpStatusCode> GetStatusAsync(HttpClient browser, string path)
    {
        using var response = await browser.GetAsync(path, Cancellation);

        return response.StatusCode;
    }

    private static string ConfirmPath(string token)
        => $"{RegistrationLink.PagePath}?{RegistrationLink.TokenParameter}={Uri.EscapeDataString(token)}";

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static string ReadToken(EmailMessage message)
    {
        var match = LinkPattern().Match(message.TextBody);
        Assert.True(match.Success, "The email contains no registration link.");

        return Uri.UnescapeDataString(match.Groups["token"].Value);
    }

    private static string WithoutAntiforgery(string html) => AntiforgeryPattern().Replace(html, string.Empty);

    private async Task<User> GetUserByEmailAsync(string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users.AsNoTracking()
            .SingleAsync(user => user.NormalizedEmail == User.Normalize(email), Cancellation);
    }

    private async Task<bool> UserExistsAsync(string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users
            .AnyAsync(user => user.NormalizedEmail == User.Normalize(email), Cancellation);
    }

    private async Task<List<Session>> GetSessionsAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Sessions.AsNoTracking()
            .Where(session => session.UserId == userId && session.RevokedAt == null)
            .ToListAsync(Cancellation);
    }

    private async Task<List<AuditEvent>> GetEventsAsync(string type, Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents.AsNoTracking()
            .Where(entry => entry.Type == type && entry.TargetId == userId.ToString())
            .ToListAsync(Cancellation);
    }

    private async Task<int> CountEventsAsync(string? type = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents
            .CountAsync(entry => type == null || entry.Type == type, Cancellation);
    }

    private async Task<string> CreateAdministratorTokenAsync()
        => await factory.IssueAccessTokenAsync(await factory.CreateAdministratorAsync(), [AdminApiScope.Name]);

    private Task<HttpResponseMessage> PutPolicyAsync(string token, bool enabled, bool requireApproval)
        => SendAsync(token, HttpMethod.Put, "/api/registration-policy", new { enabled, requireApproval });

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null)
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, HandleCookies = false });
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.SendAsync(request, Cancellation);
    }

    private async Task<HttpStatusCode> SendForStatusAsync(string token, HttpMethod method, string path)
    {
        using var response = await SendAsync(token, method, path);

        return response.StatusCode;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"(?<token>[^\"]+)\"")]
    private static partial Regex AntiforgeryPattern();

    [GeneratedRegex(@"https://\S+/account/register/confirm\?token=(?<token>[^\s""&<]+)")]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"^(?<code>\d{6})\r?$", RegexOptions.Multiline)]
    private static partial Regex CodePattern();
}
