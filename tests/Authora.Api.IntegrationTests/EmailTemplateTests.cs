// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Email;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Exceptions;

namespace Authora.Api.IntegrationTests;

/// <summary>
///     Checks the rendering of the emails: both versions contain the link or code, values and texts are HTML encoded,
///     and the layout follows the Branding.
/// </summary>
public sealed class EmailTemplateTests
{
    private static readonly Uri Link = new("https://auth.example.com/account/reset-password?token=abc&x=1");

    private static readonly EmailBranding Branding = new("Authora", "#3451b2", LogoUrl: null, "https://auth.example.com");

    public static TheoryData<string> Templates => [nameof(EmailContents.PasswordReset), nameof(EmailContents.EmailVerification)];

    public static TheoryData<EmailType> AllTypes => [.. Enum.GetValues<EmailType>()];

    [Theory]
    [MemberData(nameof(Templates))]
    public void Template_ContainsTheLinkInBothVersions(string template)
    {
        var user = User.Create("ada@example.com", "Ada", "Lovelace", "hash");

        var message = Render(Content(template, user, TimeSpan.FromMinutes(30)));

        Assert.Equal("ada@example.com", message.ToAddress);
        Assert.Equal("Ada Lovelace", message.ToName);
        Assert.Contains(Link.AbsoluteUri, message.TextBody, StringComparison.Ordinal);
        Assert.Contains("href=\"https://auth.example.com/account/reset-password?token=abc&amp;x=1\"", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("30 minutes", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("30 minutes", message.HtmlBody, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void Template_EncodesValuesInHtml(string template)
    {
        var user = User.Create("ada@example.com", "<script>alert(1)</script>", "Lovelace", "hash");

        var message = Render(Content(template, user, TimeSpan.FromHours(1)));

        Assert.DoesNotContain("<script>", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("1 hour", message.TextBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(nameof(EmailContents.PasswordChanged))]
    [InlineData(nameof(EmailContents.PasswordWasReset))]
    public void PasswordNotification_NamesTheTime_AndHasNoLink(string template)
    {
        var user = User.Create("ada@example.com", "<b>Ada</b>", "Lovelace", "hash");
        var at = new DateTime(2026, 11, 20, 14, 5, 0, DateTimeKind.Utc);

        var message = Render(template == nameof(EmailContents.PasswordChanged)
            ? EmailContents.PasswordChanged(user, at)
            : EmailContents.PasswordWasReset(user, at));

        Assert.Equal("ada@example.com", message.ToAddress);
        Assert.Contains("2026-11-20 14:05 UTC", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("2026-11-20 14:05 UTC", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("http", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<a ", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Ada&lt;/b&gt;", message.HtmlBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:ada@example.com")]
    public void Template_RejectsLinksThatAreNoHttpUrls(string link)
    {
        var user = User.Create("ada@example.com", "Ada", "Lovelace", "hash");

        Assert.Throws<ArgumentException>(() => EmailContents.PasswordReset(user, new Uri(link), TimeSpan.FromHours(1)));
    }

    [Theory]
    [InlineData(1, "1 minute")]
    [InlineData(15, "15 minutes")]
    [InlineData(90, "90 minutes")]
    [InlineData(120, "2 hours")]
    [InlineData(1440, "24 hours")]
    [InlineData(2160, "36 hours")]
    [InlineData(10080, "7 days")]
    public void FormatDuration_UsesTheLargestWholeUnit(int minutes, string expected)
    {
        Assert.Equal(expected, EmailFormat.Duration(TimeSpan.FromMinutes(minutes)));
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void BuiltInTexts_FillEveryPlaceholder_AndOnlyUseOfferedOnes(EmailType type)
    {
        var definition = EmailCatalog.Get(type);

        foreach (var text in new[] { definition.Defaults.Subject, definition.Defaults.Intro, definition.Defaults.ButtonText, definition.Defaults.Outro })
        {
            EmailText.EnsurePlaceholdersAreKnown(definition, text, "Text", "text");
        }

        Assert.Equal(definition.HasButton, definition.Defaults.ButtonText is not null);

        var message = Render(SampleContent(type));

        Assert.DoesNotContain("{{", message.Subject, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", message.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", message.HtmlBody, StringComparison.Ordinal);
        Assert.StartsWith("Hello Ada,\r\n\r\n", message.TextBody, StringComparison.Ordinal);
        Assert.Equal(definition.Purpose, message.Purpose);
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public void Override_ReplacesTheTexts_AndKeepsTheLinkOrCode(EmailType type)
    {
        var definition = EmailCatalog.Get(type);
        var texts = new EmailTexts(
            "Custom {{user.firstName}} at {{productName}}",
            "Hi {{user.firstName}} {{user.lastName}} ({{user.email}})\nsecond line\n\nfrom {{issuer}}",
            definition.HasButton ? "Go, {{user.firstName}}" : null,
            "Bye");

        var message = EmailRenderer.Render(definition, texts, SampleContent(type), Branding, EmailTemplate.DefaultLanguage);

        Assert.Equal("Custom Ada at Authora", message.Subject);
        Assert.StartsWith(
            "Hi Ada Lovelace (ada@example.com)\r\nsecond line\r\n\r\nfrom https://auth.example.com\r\n\r\n",
            message.TextBody,
            StringComparison.Ordinal);
        Assert.EndsWith("\r\n\r\nBye\r\n", message.TextBody, StringComparison.Ordinal);
        Assert.Contains("<p>Hi Ada Lovelace (ada@example.com)<br>\r\nsecond line</p>", message.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain(definition.Defaults.Outro, message.TextBody, StringComparison.Ordinal);

        switch (definition.Action)
        {
            case EmailAction.Link:
                Assert.Contains(Link.AbsoluteUri, message.TextBody, StringComparison.Ordinal);
                Assert.Contains(">Go, Ada</a>", message.HtmlBody, StringComparison.Ordinal);
                break;
            case EmailAction.Code:
                Assert.Contains("\r\n\r\n123456\r\n\r\n", message.TextBody, StringComparison.Ordinal);
                Assert.Contains(">123456</p>", message.HtmlBody, StringComparison.Ordinal);
                break;
            default:
                Assert.DoesNotContain("<a ", message.HtmlBody, StringComparison.Ordinal);
                break;
        }
    }

    [Fact]
    public void Texts_AreEncodedInHtml_SoTheyCannotAddMarkup()
    {
        var definition = EmailCatalog.Get(EmailType.PasswordReset);
        var texts = definition.Defaults with
        {
            Subject = "<i>Reset</i>",
            Intro = "<a href=\"https://evil.example\">click</a> {{user.firstName}}",
            ButtonText = "<b>Go</b>"
        };

        var message = EmailRenderer.Render(definition, texts, SampleContent(EmailType.PasswordReset), Branding, "en");

        Assert.DoesNotContain("evil.example\"", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;a href=&quot;https://evil.example&quot;&gt;click&lt;/a&gt; Ada", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Go&lt;/b&gt;", message.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("<title>&lt;i&gt;Reset&lt;/i&gt;</title>", message.HtmlBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Values_ThatLookLikePlaceholders_AreNotFilledAgain()
    {
        var user = User.Create("ada@example.com", "{{issuer}}", "Lovelace", "hash");

        var message = Render(EmailContents.PasswordChanged(user, DateTime.UtcNow));

        Assert.StartsWith("Hello {{issuer}},", message.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void AlreadyRegistered_LeavesOutTheParagraphWithTheResetLink_WhenItIsNotOffered()
    {
        var user = User.Create("ada@example.com", "Ada", "Lovelace", "hash");
        var signIn = new Uri("https://auth.example.com/account/login");

        var withReset = Render(EmailContents.AlreadyRegistered(user, signIn, new Uri("https://auth.example.com/account/forgot-password")));
        var withoutReset = Render(EmailContents.AlreadyRegistered(user, signIn, resetLink: null));

        Assert.Contains("If you forgot your password, choose a new one at https://auth.example.com/account/forgot-password.", withReset.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("forgot", withoutReset.TextBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("forgot", withoutReset.HtmlBody, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Sign in with this address instead.", withoutReset.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public void Layout_FollowsTheBranding()
    {
        var withLogo = new EmailBranding("Northwind", "#0b6e4f", "https://auth.example.com/branding/logo?v=abc", "https://auth.example.com");
        var definition = EmailCatalog.Get(EmailType.PasswordReset);

        var logo = EmailRenderer.Render(definition, definition.Defaults, SampleContent(EmailType.PasswordReset), withLogo, "en");
        var name = EmailRenderer.Render(definition, definition.Defaults, SampleContent(EmailType.PasswordReset), withLogo with { LogoUrl = null }, "en");

        Assert.Contains("<img src=\"https://auth.example.com/branding/logo?v=abc\" alt=\"Northwind\"", logo.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("background:#0b6e4f;", logo.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", name.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("font-weight:600;\">Northwind</p>", name.HtmlBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{{user.password}}")]
    [InlineData("{{ validFor }} and {{resetAt}}")]
    [InlineData("{{}}")]
    public void UnknownPlaceholders_AreRejected(string text)
    {
        var definition = EmailCatalog.Get(EmailType.PasswordReset);

        var exception = Assert.Throws<DomainValidationException>(() => EmailText.EnsurePlaceholdersAreKnown(definition, text, "Intro", "intro"));

        Assert.Contains("unknown placeholder", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Placeholders_AllowSpacesInsideTheBraces()
    {
        var definition = EmailCatalog.Get(EmailType.PasswordReset);

        EmailText.EnsurePlaceholdersAreKnown(definition, "{{ user.firstName }}", "Intro", "intro");

        Assert.Equal("Hi Ada", EmailText.FillLine("Hi {{ user.firstName }}", new Dictionary<string, string?> { ["user.firstName"] = "Ada" }));
    }

    private static EmailMessage Render(EmailContent content)
    {
        var definition = EmailCatalog.Get(content.Type);

        return EmailRenderer.Render(definition, definition.Defaults, content, Branding, EmailTemplate.DefaultLanguage);
    }

    private static EmailContent Content(string template, User user, TimeSpan validFor) => template switch
    {
        nameof(EmailContents.PasswordReset) => EmailContents.PasswordReset(user, Link, validFor),
        _ => EmailContents.EmailVerification(user, Link, validFor)
    };

    /// <summary>
    ///     The content of an email of any type, for Ada Lovelace.
    /// </summary>
    internal static EmailContent SampleContent(EmailType type)
    {
        var user = User.Create("ada@example.com", "Ada", "Lovelace", "hash");
        var now = new DateTime(2026, 11, 20, 14, 5, 0, DateTimeKind.Utc);
        var validFor = TimeSpan.FromHours(1);
        var registration = PendingRegistration.Create(
            Core.Domain.ValueObjects.SecretHash.FromHashedValue("hash"), "ada@example.com", "Ada", "Lovelace", null, now, validFor);

        return type switch
        {
            EmailType.PasswordReset => EmailContents.PasswordReset(user, Link, validFor),
            EmailType.Invitation => EmailContents.Invitation(user, Link, validFor),
            EmailType.InvitationWithoutPassword => EmailContents.Invitation(user, Link, validFor, withPassword: false),
            EmailType.EmailVerification => EmailContents.EmailVerification(user, Link, validFor),
            EmailType.PasswordChanged => EmailContents.PasswordChanged(user, now),
            EmailType.PasswordWasReset => EmailContents.PasswordWasReset(user, now),
            EmailType.EmailChanged => EmailContents.EmailChanged(user, "ada.old@example.com", now) with { ToAddress = "ada@example.com" },
            EmailType.SignInCode => EmailContents.SignInCode(user, "123456", validFor),
            EmailType.Registration => EmailContents.Registration(registration, Link, validFor),
            EmailType.AlreadyRegistered => EmailContents.AlreadyRegistered(user, Link, new Uri("https://auth.example.com/account/forgot-password")),
            EmailType.AccountApproved => EmailContents.AccountApproved(user, Link),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}
