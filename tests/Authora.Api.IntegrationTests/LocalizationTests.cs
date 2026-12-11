// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using Authora.Api.Authentication;
using Authora.Api.Localization;
using Authora.Api.Pages.Account;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Email;
using Authora.Core.Application.Localization;
using Authora.Core.Application.Registration;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Infrastructure.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

using LocalizationOptions = Authora.Core.Application.Localization.LocalizationOptions;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the languages of the pages and emails: the order in which the language is chosen (<c>ui_locales</c>,
///     the User's saved language, <c>Accept-Language</c>, the default), the language a User saves on their account,
///     the <c>locale</c> claim, emails in the recipient's language, the fallback of customized templates and of
///     missing translations.
/// </summary>
public sealed partial class LocalizationTests(AuthoraApiFactory factory) : IClassFixture<AuthoraApiFactory>
{
    private const string Password = "correct-horse-battery-staple";

    private const string TemplatesPath = "/api/email-templates";

    private readonly HttpClient _client = factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Page_WithoutPreference_IsInTheDefaultLanguage()
    {
        using var response = await GetAsync(SessionAuthenticationHandler.SignInPath);
        var html = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<html lang=\"en\"", html, StringComparison.Ordinal);
        Assert.Contains("Enter your email and password to continue.", html, StringComparison.Ordinal);
        Assert.Equal("en", Assert.Single(response.Content.Headers.ContentLanguage));
    }

    [Theory]
    [InlineData("de", "de")]
    [InlineData("de-AT, en;q=0.5", "de")]
    [InlineData("fr, de;q=0.8, en;q=0.5", "de")]
    [InlineData("en-GB, de;q=0.5", "en")]
    [InlineData("fr", "en")]
    public async Task Page_FollowsAcceptLanguage(string acceptLanguage, string expected)
    {
        using var response = await GetAsync(SessionAuthenticationHandler.SignInPath, acceptLanguage: acceptLanguage);
        var html = await ReadAsync(response);

        Assert.Contains($"<html lang=\"{expected}\"", html, StringComparison.Ordinal);
        Assert.Contains(
            expected == "de" ? "Geben Sie Ihre E-Mail-Adresse und Ihr Passwort ein, um fortzufahren." : "Enter your email and password to continue.",
            html,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavedLanguage_ComesBeforeAcceptLanguage()
    {
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        await SetLocaleAsync(userId, "de");

        using var response = await GetAsync(AccountModel.PagePath, await factory.CreateSessionAsync(userId), "en");
        var html = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<html lang=\"de\"", html, StringComparison.Ordinal);
        Assert.Contains("Persönliche Daten", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UiLocales_ComeBeforeTheSavedLanguage_OnTheConsentScreen()
    {
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        await SetLocaleAsync(userId, "en");

        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["ui_locales"] = "fr de";

        using var request = new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString("/oauth/authorize", parameters));
        request.Headers.Add("Cookie", $"{SessionCookie.Name}={await factory.CreateSessionAsync(userId)}");
        request.Headers.Add("Accept-Language", "en");

        using var response = await _client.SendAsync(request, Cancellation);
        var html = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("möchte auf Ihr Konto zugreifen", html, StringComparison.Ordinal);
        Assert.Contains("name=\"ui_locales\" value=\"fr de\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UiLocales_StayWithTheSignIn()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["ui_locales"] = "de";

        using var authorize = await AuthorizationCodeFlow.GetAsync(_client, parameters, sessionToken: null);

        Assert.Equal(HttpStatusCode.Redirect, authorize.StatusCode);
        var signIn = authorize.Headers.Location!.OriginalString;
        Assert.Contains("ui_locales%3Dde", signIn, StringComparison.Ordinal);

        using var page = await GetAsync(signIn, acceptLanguage: "en");
        var html = await ReadAsync(page);

        Assert.Contains("<html lang=\"de\"", html, StringComparison.Ordinal);
        Assert.Contains("Anmelden", html, StringComparison.Ordinal);

        // Also on a page whose ReturnUrl leads there through another page.
        using var nested = await GetAsync($"{SecondFactorModel.PagePath}?returnUrl={Uri.EscapeDataString(signIn)}", acceptLanguage: "en");

        Assert.Contains("<html lang=\"de\"", await ReadAsync(nested), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UiLocales_OfAPushedRequest_ChooseTheLanguage()
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["ui_locales"] = "de";

        using var form = new FormUrlEncodedContent(parameters.Select(parameter => new KeyValuePair<string, string>(parameter.Key, parameter.Value!)));
        using var push = await _client.PostAsync("/oauth/par", form, Cancellation);

        Assert.Equal(HttpStatusCode.Created, push.StatusCode);

        var requestUri = (await push.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("request_uri").GetString()!;
        var returnUrl = QueryHelpers.AddQueryString("/oauth/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = clientId.ToString(),
            ["request_uri"] = requestUri
        });

        using var page = await GetAsync($"{SessionAuthenticationHandler.SignInPath}?returnUrl={Uri.EscapeDataString(returnUrl)}", acceptLanguage: "en");

        Assert.Contains("<html lang=\"de\"", await ReadAsync(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RateLimitedRequest_IsRejectedBeforeTheLanguageIsChosen()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("Authora:RateLimiting:SignInPermitsPerMinute", "1"));
        using var client = limited.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false, HandleCookies = false });

        using var firstForm = new FormUrlEncodedContent([new("returnUrl", "/oauth/authorize?ui_locales=de")]);
        using var first = await client.PostAsync(SessionAuthenticationHandler.SignInPath, firstForm, Cancellation);

        Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
        Assert.Equal(["de"], first.Content.Headers.ContentLanguage);

        using var secondForm = new FormUrlEncodedContent([new("returnUrl", "/oauth/authorize?ui_locales=de")]);
        using var second = await client.PostAsync(SessionAuthenticationHandler.SignInPath, secondForm, Cancellation);

        // Choosing the language sets the header, and reads the form and a pushed request before.
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Empty(second.Content.Headers.ContentLanguage);
    }

    [Theory]
    [InlineData(null, "en")]
    [InlineData("de", "de")]
    public async Task UiLocales_NotOffered_LeaveTheChoiceToTheNextSource(string? acceptLanguage, string expected)
    {
        var (clientId, redirectUri) = await factory.CreatePublicClientAsync("openid");
        var parameters = AuthorizationCodeFlow.Parameters(clientId, redirectUri, "openid");
        parameters["ui_locales"] = "fr it";

        var returnUrl = QueryHelpers.AddQueryString("/oauth/authorize", parameters);

        using var page = await GetAsync($"{SessionAuthenticationHandler.SignInPath}?returnUrl={Uri.EscapeDataString(returnUrl)}", acceptLanguage: acceptLanguage);

        Assert.Contains($"<html lang=\"{expected}\"", await ReadAsync(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EndSession_FollowsItsUiLocales()
    {
        using var response = await GetAsync("/oauth/logout?ui_locales=de", acceptLanguage: "en");
        var html = await ReadAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<html lang=\"de\"", html, StringComparison.Ordinal);
        Assert.Contains("Sie sind abgemeldet", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EndSession_Confirmation_KeepsTheUiLocales()
    {
        var session = await factory.CreateSessionAsync(await factory.CreateUserAsync());

        using var response = await GetAsync("/oauth/logout?ui_locales=de", session, "en");
        var html = await ReadAsync(response);

        Assert.Contains("Angemeldet bleiben", html, StringComparison.Ordinal);
        Assert.Contains("name=\"ui_locales\" value=\"de\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Discovery_ListsTheOfferedLanguages()
    {
        using var response = await _client.GetAsync("/.well-known/openid-configuration", Cancellation);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

        Assert.Equal(["en", "de"], document.GetProperty("ui_locales_supported").EnumerateArray().Select(value => value.GetString()));
        Assert.Contains("locale", document.GetProperty("claims_supported").EnumerateArray().Select(value => value.GetString()));
    }

    [Fact]
    public async Task ChooseLanguage_SavesIt_ShowsThePageInIt_AndReleasesTheClaim()
    {
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        var html = await ChooseLanguageAsync(session, "de", "en");

        Assert.Contains("<html lang=\"de\"", html, StringComparison.Ordinal);
        Assert.Contains("Ihre Sprache wurde gespeichert.", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"de\" lang=\"de\" selected=\"selected\">Deutsch</option>", html, StringComparison.Ordinal);
        Assert.Equal("de", (await GetUserAsync(userId)).Locale);

        var changed = Assert.Single(await GetEventsAsync(AuditEventTypes.Account.ProfileUpdated, userId));
        Assert.Equal("Fields: Language (de)", changed.Details);

        var token = await factory.IssueAccessTokenAsync(userId, ["openid", "profile"]);
        Assert.Equal("de", (await GetUserInfoAsync(token)).GetProperty("locale").GetString());

        // Back to the browser's language: the page follows Accept-Language again, and the claim is left out.
        html = await ChooseLanguageAsync(session, string.Empty, "en");

        Assert.Contains("<html lang=\"en\"", html, StringComparison.Ordinal);
        Assert.Contains(AccountModel.LanguageSavedMessage, html, StringComparison.Ordinal);
        Assert.Null((await GetUserAsync(userId)).Locale);
        Assert.False((await GetUserInfoAsync(token)).TryGetProperty("locale", out _));
    }

    [Fact]
    public async Task ChooseLanguage_NotOffered_IsRejected()
    {
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        await SetLocaleAsync(userId, "de");

        var html = await PostAsync($"{AccountModel.PagePath}?handler=Language", await factory.CreateSessionAsync(userId), [new("language", "fr")]);

        Assert.Contains("Diese Sprache wird nicht angeboten.", html, StringComparison.Ordinal);
        Assert.Equal("de", (await GetUserAsync(userId)).Locale);
        Assert.Empty(await GetEventsAsync(AuditEventTypes.Account.ProfileUpdated, userId));
    }

    [Fact]
    public async Task ValidationMessagesAndDates_FollowTheLanguage()
    {
        var (userId, _) = await factory.CreateUserWithPasswordAsync(Password);
        var session = await factory.CreateSessionAsync(userId);

        var html = await PostAsync(AccountModel.PagePath, session, [new("FirstName", string.Empty), new("LastName", "User")], "de");

        Assert.Contains("Geben Sie Ihren Vornamen ein.", html, StringComparison.Ordinal);

        var today = DateTime.UtcNow;
        Assert.Contains(today.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), html, StringComparison.Ordinal);

        using var english = await GetAsync(AccountModel.PagePath, session, "en");
        Assert.Contains(today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), await ReadAsync(english), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AdminApi_StaysEnglish_WhateverTheBrowserAsks()
    {
        var token = await CreateAdministratorTokenAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{TemplatesPath}/newsletter");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Accept-Language", "de");

        using var response = await _client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentLanguage);
    }

    [Fact]
    public async Task Email_IsWrittenInTheLanguageOfTheUser()
    {
        var token = await CreateAdministratorTokenAsync();
        var (germanId, germanEmail) = await factory.CreateUserWithPasswordAsync(Password);
        var (englishId, englishEmail) = await factory.CreateUserWithPasswordAsync(Password);
        await SetLocaleAsync(germanId, "de");

        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Post, $"/api/users/{germanId}/password-reset"));
        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Post, $"/api/users/{englishId}/password-reset"));

        var german = Assert.Single(factory.EmailSender.SentTo(germanEmail));
        Assert.Equal("Passwort zurücksetzen", german.Subject);
        Assert.StartsWith("Hallo Test,", german.TextBody, StringComparison.Ordinal);
        Assert.Contains("<html lang=\"de\">", german.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotMatch(EnglishDuration(), german.TextBody);

        var english = Assert.Single(factory.EmailSender.SentTo(englishEmail));
        Assert.Equal("Reset your password", english.Subject);
        Assert.Contains("<html lang=\"en\">", english.HtmlBody, StringComparison.Ordinal);
        Assert.Matches(EnglishDuration(), english.TextBody);
    }

    [Fact]
    public async Task Registration_IsWrittenInTheLanguageOfThePage_AndKeepsIt()
    {
        await EnableRegistrationAsync();
        var email = $"{Guid.NewGuid():N}@example.com";

        using var browser = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = AuthoraApiFactory.BaseAddress, AllowAutoRedirect = false });
        browser.DefaultRequestHeaders.Add("Accept-Language", "de");

        using (var page = await browser.GetAsync(RegistrationLink.RegisterPath, Cancellation))
        {
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);

            var antiforgery = await AuthorizationCodeFlow.ReadAntiforgeryAsync(page);

            using var form = new FormUrlEncodedContent(
            [
                new("Email", email),
                new("FirstName", "Ada"),
                new("LastName", "Lovelace"),
                new("__RequestVerificationToken", antiforgery.Token)
            ]);
            using var post = await browser.PostAsync(RegistrationLink.RegisterPath, form, Cancellation);

            Assert.Equal(HttpStatusCode.OK, post.StatusCode);
        }

        var message = Assert.Single(await factory.EmailSender.WaitForAsync(email));

        Assert.Equal("Bestätigen Sie Ihre E-Mail-Adresse, um Ihr Konto zu erstellen", message.Subject);
        Assert.Contains("<html lang=\"de\">", message.HtmlBody, StringComparison.Ordinal);

        await using var scope = factory.Services.CreateAsyncScope();
        var registration = await scope.ServiceProvider.GetRequiredService<AuthoraContext>().PendingRegistrations
            .AsNoTracking()
            .SingleAsync(request => request.Email == email, Cancellation);

        Assert.Equal("de", registration.Locale);
    }

    [Fact]
    public async Task Template_OfTheLanguage_ThenOfTheDefaultLanguage_ThenTheBuiltInTexts()
    {
        var token = await CreateAdministratorTokenAsync();
        var content = EmailTemplateTests.SampleContent(EmailType.PasswordReset) with { Language = "de" };

        try
        {
            // Neither is changed: the built-in German texts.
            var builtIn = await ComposeAsync(content);
            Assert.Equal("Passwort zurücksetzen", builtIn.Subject);
            Assert.Contains("<html lang=\"de\">", builtIn.HtmlBody, StringComparison.Ordinal);

            // Only the default language is changed: the whole email in it, also its values.
            await PutTemplateAsync(token, "en", "Custom subject", "Hi {{user.firstName}}, valid for {{validFor}}:");
            var fallback = await ComposeAsync(content);
            Assert.Equal("Custom subject", fallback.Subject);
            Assert.Contains("<html lang=\"en\">", fallback.HtmlBody, StringComparison.Ordinal);
            Assert.Matches(EnglishDuration(), fallback.TextBody);
            Assert.Contains("Choose a new password", fallback.HtmlBody, StringComparison.Ordinal);

            // The own language is changed too: it wins, with the German built-in button.
            await PutTemplateAsync(token, "de", "Eigener Betreff", "Hallo {{user.firstName}}, gültig für {{validFor}}:");
            var own = await ComposeAsync(content);
            Assert.Equal("Eigener Betreff", own.Subject);
            Assert.Contains("<html lang=\"de\">", own.HtmlBody, StringComparison.Ordinal);
            Assert.DoesNotMatch(EnglishDuration(), own.TextBody);
            Assert.Contains("Neues Passwort festlegen", WebUtility.HtmlDecode(own.HtmlBody), StringComparison.Ordinal);

            // An English recipient never gets the German template.
            var english = await ComposeAsync(content with { Language = null });
            Assert.Equal("Custom subject", english.Subject);
        }
        finally
        {
            await ResetTemplateAsync(token, "de");
            await ResetTemplateAsync(token, "en");
        }
    }

    [Fact]
    public async Task TestEmail_WithoutABody_HasTheTextsARecipientGets()
    {
        var adminId = await factory.CreateAdministratorAsync();
        var token = await factory.IssueAccessTokenAsync(adminId, [AdminApiScope.Name]);
        var admin = await GetUserAsync(adminId);
        const string TestPath = $"{TemplatesPath}/password-reset/test?language=de";

        try
        {
            // Nothing is changed: the built-in German texts.
            Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Post, TestPath));

            // Only the default language is changed: its texts, also with its values.
            await PutTemplateAsync(token, "en", "Custom subject", "Hi {{user.firstName}}, valid for {{validFor}}:");
            Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Post, TestPath));

            // A draft is tried in its own language, without the fallback.
            using (var draft = await SendAsync(token, HttpMethod.Post, TestPath, new { subject = "Entwurf" }))
            {
                Assert.Equal(HttpStatusCode.NoContent, draft.StatusCode);
            }

            var sent = await factory.EmailSender.WaitForAsync(admin.Email, 3);

            Assert.Equal("[Test] Passwort zurücksetzen", sent[0].Subject);
            Assert.Contains("<html lang=\"de\">", sent[0].HtmlBody, StringComparison.Ordinal);

            Assert.Equal("[Test] Custom subject", sent[1].Subject);
            Assert.Contains("<html lang=\"en\">", sent[1].HtmlBody, StringComparison.Ordinal);
            Assert.Contains("valid for 1 hour:", sent[1].TextBody, StringComparison.Ordinal);

            Assert.Equal("[Test] Entwurf", sent[2].Subject);
            Assert.Contains("<html lang=\"de\">", sent[2].HtmlBody, StringComparison.Ordinal);
        }
        finally
        {
            await ResetTemplateAsync(token, "en");
        }
    }

    [Fact]
    public async Task TemplatesAdminApi_WorksPerLanguage()
    {
        var token = await CreateAdministratorTokenAsync();

        try
        {
            using (var get = await SendAsync(token, HttpMethod.Get, $"{TemplatesPath}/password-reset?language=DE"))
            {
                var email = await get.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

                Assert.Equal(HttpStatusCode.OK, get.StatusCode);
                Assert.Equal("de", email.GetProperty("language").GetString());
                Assert.Equal("en", email.GetProperty("defaultLanguage").GetString());
                Assert.Equal(["en", "de"], email.GetProperty("languages").EnumerateArray().Select(language => language.GetString()));
                Assert.Equal("Passwort zurücksetzen", email.GetProperty("defaults").GetProperty("subject").GetString());
                Assert.Equal("1 Stunde", email.GetProperty("placeholders").EnumerateArray().Single(placeholder => placeholder.GetProperty("name").GetString() == "validFor").GetProperty("example").GetString());
            }

            await PutTemplateAsync(token, "de", "Eigener Betreff", null);

            using (var list = await SendAsync(token, HttpMethod.Get, $"{TemplatesPath}?language=de"))
            {
                var reset = (await list.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).EnumerateArray()
                    .Single(email => email.GetProperty("type").GetString() == "password-reset");

                Assert.True(reset.GetProperty("customized").GetBoolean());
                Assert.Equal(["de"], reset.GetProperty("customizedLanguages").EnumerateArray().Select(language => language.GetString()));
            }

            using (var list = await SendAsync(token, HttpMethod.Get, TemplatesPath))
            {
                var reset = (await list.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).EnumerateArray()
                    .Single(email => email.GetProperty("type").GetString() == "password-reset");

                Assert.False(reset.GetProperty("customized").GetBoolean());
            }

            Assert.Equal(HttpStatusCode.BadRequest, await SendForStatusAsync(token, HttpMethod.Get, $"{TemplatesPath}/password-reset?language=fr"));
            Assert.Equal(HttpStatusCode.BadRequest, await SendForStatusAsync(token, HttpMethod.Get, $"{TemplatesPath}?language=fr"));
        }
        finally
        {
            await ResetTemplateAsync(token, "de");
        }

        var resets = await GetEventsAsync(AuditEventTypes.EmailTemplates.Reset, actor: null);
        Assert.Contains(resets, entry => entry.Details == "Language de");
    }

    [Fact]
    public void MissingTranslation_ShowsTheEnglishText()
    {
        var localizer = factory.Services.GetRequiredService<IStringLocalizer<PageTexts>>();
        var previous = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");

            Assert.Equal("Anmelden", localizer["Sign in"].Value);

            var missing = localizer["Sign in with {0}, a text without translation", "Example"];
            Assert.True(missing.ResourceNotFound);
            Assert.Equal("Sign in with Example, a text without translation", missing.Value);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void BuiltInGermanTexts_FillEveryPlaceholder_AndOnlyUseOfferedOnes(EmailType type)
    {
        var definition = EmailCatalog.Get(type);
        var texts = definition.DefaultsFor("de");

        foreach (var text in new[] { texts.Subject, texts.Intro, texts.ButtonText, texts.Outro })
        {
            EmailText.EnsurePlaceholdersAreKnown(definition, text, "Text", "text");
        }

        Assert.Equal(definition.HasButton, texts.ButtonText is not null);
        Assert.NotEqual(definition.Defaults.Subject, texts.Subject);
        Assert.StartsWith("Hallo {{user.firstName}},\n\n", texts.Intro, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, "1 Minute")]
    [InlineData(90, "90 Minuten")]
    [InlineData(60, "1 Stunde")]
    [InlineData(1440, "24 Stunden")]
    [InlineData(10080, "7 Tage")]
    public void Duration_IsFormattedInTheLanguage(int minutes, string expected)
    {
        Assert.Equal(expected, EmailFormat.Duration(TimeSpan.FromMinutes(minutes), "de"));
    }

    [Fact]
    public void Time_IsFormattedInTheLanguage()
    {
        var at = new DateTime(2026, 11, 20, 14, 5, 0, DateTimeKind.Utc);

        Assert.Equal("2026-11-20 14:05 UTC", EmailFormat.Time(at, "en"));
        Assert.Equal("20.11.2026, 14:05 UTC", EmailFormat.Time(at, "de"));
    }

    [Fact]
    public void EveryTextOfThePages_HasAGermanTranslation()
    {
        var api = Path.Combine(FindRepositoryRoot(), "src", "Authora.Api");
        var names = XDocument.Load(Path.Combine(api, "Localization", "PageTexts.de.resx"))
            .Root!.Elements("data").Select(data => (string)data.Attribute("name")!).ToList();
        var translated = names.ToHashSet(StringComparer.Ordinal);

        // Resource names ignore case, so two texts that differ only in case would lose one translation.
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var used = Directory.EnumerateFiles(Path.Combine(api, "Pages"), "*.cshtml", SearchOption.AllDirectories)
            .SelectMany(file => TextKey().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups["key"].Value.Replace("\\\"", "\"", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(used);
        Assert.All(used, key => Assert.True(translated.Contains(key), $"No German translation of: {key}"));
    }

    [Theory]
    [InlineData(new[] { "fr" }, "en", false)]
    [InlineData(new[] { "de", "de" }, "de", false)]
    [InlineData(new[] { "de" }, "en", false)]
    [InlineData(new[] { "DE" }, "de", true)]
    [InlineData(new string[0], "de", true)]
    public void Options_AreValidated(string[] languages, string defaultLanguage, bool valid)
    {
        var result = new LocalizationOptionsValidator().Validate(null, new LocalizationOptions { Languages = [.. languages], DefaultLanguage = defaultLanguage });

        Assert.Equal(valid, result.Succeeded);
    }

    public static TheoryData<EmailType> AllTypes => [.. Enum.GetValues<EmailType>()];

    [GeneratedRegex(@"\d+ (hour|hours|minute|minutes|days)\b")]
    private static partial Regex EnglishDuration();

    // A text of a view: T["…"] or H["…"], with escaped quotes inside.
    [GeneratedRegex(@"\b[TH]\[""(?<key>(?:[^""\\]|\\.)*)""")]
    private static partial Regex TextKey();

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Authora.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    private async Task<EmailMessage> ComposeAsync(EmailContent content)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<EmailComposer>().ComposeAsync(content, Cancellation);
    }

    private async Task PutTemplateAsync(string token, string language, string subject, string? intro)
    {
        using var response = await SendAsync(token, HttpMethod.Put, $"{TemplatesPath}/password-reset?language={language}", new { subject, intro });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task ResetTemplateAsync(string token, string language)
    {
        Assert.Equal(HttpStatusCode.NoContent, await SendForStatusAsync(token, HttpMethod.Delete, $"{TemplatesPath}/password-reset?language={language}"));
    }

    private async Task EnableRegistrationAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();

        var registration = await context.RegistrationPolicies.SingleOrDefaultAsync(Cancellation)
            ?? context.Add(RegistrationPolicy.CreateDefault()).Entity;
        registration.Update(enabled: true, requireApproval: false);

        await context.SaveChangesAsync(Cancellation);
    }

    private async Task SetLocaleAsync(Guid userId, string? locale)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthoraContext>();
        var user = await context.Users.SingleAsync(candidate => candidate.Id == userId, Cancellation);

        user.SetLocale(locale);
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<User> GetUserAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().Users.AsNoTracking().SingleAsync(user => user.Id == userId, Cancellation);
    }

    private async Task<List<AuditEvent>> GetEventsAsync(string type, Guid? actor)
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AuthoraContext>().AuditEvents
            .AsNoTracking()
            .Where(entry => entry.Type == type && (actor == null || entry.ActorUserId == actor))
            .ToListAsync(Cancellation);
    }

    private async Task<JsonElement> GetUserInfoAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/oauth/userinfo");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private async Task<string> CreateAdministratorTokenAsync()
        => await factory.IssueAccessTokenAsync(await factory.CreateAdministratorAsync(), [AdminApiScope.Name]);

    private async Task<HttpResponseMessage> GetAsync(string path, string? sessionToken = null, string? acceptLanguage = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        if (sessionToken is not null)
        {
            request.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}");
        }

        if (acceptLanguage is not null)
        {
            request.Headers.Add("Accept-Language", acceptLanguage);
        }

        return await _client.SendAsync(request, Cancellation);
    }

    // The page is shown in the new language after a redirect.
    private async Task<string> ChooseLanguageAsync(string sessionToken, string language, string acceptLanguage)
    {
        using var response = await SendFormAsync($"{AccountModel.PagePath}?handler=Language", sessionToken, [new("language", language)], acceptLanguage);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"{AccountModel.PagePath}?{AccountModel.LanguageSavedParameter}", response.Headers.Location!.OriginalString);

        using var page = await GetAsync(response.Headers.Location.OriginalString, sessionToken, acceptLanguage);

        return await ReadAsync(page);
    }

    private async Task<string> PostAsync(string path, string sessionToken, KeyValuePair<string, string>[] fields, string? acceptLanguage = null)
    {
        using var response = await SendFormAsync(path, sessionToken, fields, acceptLanguage);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await ReadAsync(response);
    }

    private async Task<HttpResponseMessage> SendFormAsync(string path, string sessionToken, KeyValuePair<string, string>[] fields, string? acceptLanguage)
    {
        (string Token, string Cookie) antiforgery;

        using (var page = await GetAsync(AccountModel.PagePath, sessionToken, acceptLanguage))
        {
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);

            antiforgery = await AuthorizationCodeFlow.ReadAntiforgeryAsync(page);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new FormUrlEncodedContent([.. fields, new("__RequestVerificationToken", antiforgery.Token)])
        };
        request.Headers.Add("Cookie", $"{SessionCookie.Name}={sessionToken}; {antiforgery.Cookie}");

        if (acceptLanguage is not null)
        {
            request.Headers.Add("Accept-Language", acceptLanguage);
        }

        return await _client.SendAsync(request, Cancellation);
    }

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await _client.SendAsync(request, Cancellation);
    }

    private async Task<HttpStatusCode> SendForStatusAsync(string token, HttpMethod method, string path)
    {
        using var response = await SendAsync(token, method, path);

        return response.StatusCode;
    }

    private static Task<string> ReadAsync(HttpResponseMessage response) => response.Content.ReadAsStringAsync(Cancellation);
}
