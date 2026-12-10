// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Appearance;
using Authora.Core.Application.Appearance.Get;
using Authora.Core.Application.Email;
using Authora.Core.Application.Localization;
using Authora.Core.Application.Registration;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.EmailTemplates;

/// <summary>
///     Represents an email in the list of emails.
/// </summary>
/// <param name="Type" example="password-reset">The email.</param>
/// <param name="Name" example="Password reset">The name shown in the admin interface.</param>
/// <param name="Description" example="The link to choose a new password.">When the email is sent.</param>
/// <param name="Customized" example="false">Whether an administrator changed one of its texts in the requested language.</param>
/// <param name="ModifiedAt">When its texts in the requested language were last changed, in UTC, or null.</param>
/// <param name="CustomizedLanguages">The languages in which an administrator changed its texts, e.g. <c>["en", "de"]</c>.</param>
public sealed record EmailTemplateSummaryResponse(string Type, string Name, string Description, bool Customized, DateTime? ModifiedAt, IReadOnlyList<string> CustomizedLanguages);

/// <summary>
///     Represents the texts of an email, with the built-in ones and what the live preview needs.
/// </summary>
/// <param name="Type" example="password-reset">The email.</param>
/// <param name="Name" example="Password reset">The name shown in the admin interface.</param>
/// <param name="Description" example="The link to choose a new password.">When the email is sent.</param>
/// <param name="Language" example="en">The language of the texts.</param>
/// <param name="Languages">The offered languages, see <c>Authora:Localization:Languages</c>; the first is not necessarily the default.</param>
/// <param name="DefaultLanguage" example="en">The default language, whose changed texts an email in another language falls back to when its own are not changed.</param>
/// <param name="Customized" example="false">Whether an administrator changed one of its texts.</param>
/// <param name="Texts">The texts that apply: those an administrator changed, the built-in ones for the others.</param>
/// <param name="Defaults">The built-in texts in the language.</param>
/// <param name="Action" example="Link">What Authora inserts between the texts: <c>None</c>, <c>Link</c> (a button and the plain link) or <c>Code</c>.</param>
/// <param name="Placeholders">The placeholders the texts can contain, with an example value each.</param>
/// <param name="Preview">The parts of the Branding and the sample link or code for the preview.</param>
/// <param name="ModifiedAt">When its texts were last changed, in UTC, or null.</param>
public sealed record EmailTemplateResponse(
    string Type,
    string Name,
    string Description,
    string Language,
    IReadOnlyList<string> Languages,
    string DefaultLanguage,
    bool Customized,
    EmailTexts Texts,
    EmailTexts Defaults,
    string Action,
    IReadOnlyList<EmailPlaceholderResponse> Placeholders,
    EmailPreviewResponse Preview,
    DateTime? ModifiedAt);

/// <summary>
///     Represents a placeholder of an email.
/// </summary>
/// <param name="Name" example="user.firstName">The name, written as <c>{{name}}</c>.</param>
/// <param name="Description" example="The first name of the recipient.">What it is replaced with.</param>
/// <param name="Optional" example="false">Whether it can be empty; a paragraph with an empty placeholder is left out.</param>
/// <param name="Example" example="Ada">The sample value of the preview and the test email.</param>
public sealed record EmailPlaceholderResponse(string Name, string Description, bool Optional, string? Example);

/// <summary>
///     Represents what the preview of an email shows besides its texts.
/// </summary>
/// <param name="ProductName" example="Authora">The product name of the Branding, shown when there is no logo.</param>
/// <param name="AccentColor" example="#3451b2">The color of the button.</param>
/// <param name="LogoUrl" example="/branding/logo?v=1a2b3c4d5e6f7a8b">The path of the logo, or null.</param>
/// <param name="Link" example="https://auth.example.com/account/login">The sample link, or null for an email without one.</param>
/// <param name="Code" example="123456">The sample code, or null for an email without one.</param>
public sealed record EmailPreviewResponse(string ProductName, string AccentColor, string? LogoUrl, string? Link, string? Code);

/// <summary>
///     Builds the responses and the sample values of the preview and the test email.
/// </summary>
internal static class EmailTemplateResponses
{
    public const string SampleCode = "123456";

    public static EmailTemplateSummaryResponse Summary(EmailDefinition definition, IReadOnlyList<EmailTemplate> templates, string language)
    {
        var template = templates.FirstOrDefault(candidate => candidate.Language == language);
        var customized = template is { IsCustomized: true };

        return new EmailTemplateSummaryResponse(
            definition.Slug,
            definition.Name,
            definition.Description,
            customized,
            customized ? template!.ModifiedAt ?? template.CreatedAt : null,
            [.. templates.Where(candidate => candidate.IsCustomized).Select(candidate => candidate.Language).Order(StringComparer.Ordinal)]);
    }

    public static EmailTemplateResponse Create(
        EmailDefinition definition,
        EmailTemplate? template,
        string language,
        SupportedLanguages languages,
        BrandingSnapshot branding,
        string issuer,
        DateTime now)
    {
        var examples = SampleValues(definition, branding.ProductName, issuer, now, language);
        var defaults = definition.DefaultsFor(language);

        return new EmailTemplateResponse(
            definition.Slug,
            definition.Name,
            definition.Description,
            language,
            languages.All,
            languages.Default,
            template is { IsCustomized: true },
            defaults.With(template),
            defaults,
            definition.Action.ToString(),
            [.. definition.Placeholders.Select(placeholder => new EmailPlaceholderResponse(
                placeholder.Name,
                placeholder.Description,
                placeholder.Optional,
                examples.GetValueOrDefault(placeholder.Name)))],
            new EmailPreviewResponse(
                branding.ProductName,
                branding.AccentColor.ToString(),
                branding.HasLogo ? $"{GetBrandingService.LogoPath}?v={branding.Version}" : null,
                definition.Action == EmailAction.Link ? SampleLink(issuer).AbsoluteUri : null,
                definition.Action == EmailAction.Code ? SampleCode : null),
            template?.ModifiedAt ?? template?.CreatedAt);
    }

    /// <summary>
    ///     The link of the preview and the test email: the sign-in page, which is harmless to open.
    /// </summary>
    public static Uri SampleLink(string issuer) => new(issuer + RegistrationLink.SignInPath, UriKind.Absolute);

    /// <summary>
    ///     A sample value for every placeholder of the email, including <c>{{productName}}</c> and <c>{{issuer}}</c>,
    ///     formatted in the language.
    /// </summary>
    public static Dictionary<string, string?> SampleValues(EmailDefinition definition, string productName, string issuer, DateTime now, string language)
    {
        var all = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [EmailPlaceholders.UserFirstName] = "Ada",
            [EmailPlaceholders.UserLastName] = "Lovelace",
            [EmailPlaceholders.UserEmail] = "ada@example.com",
            [EmailPlaceholders.ProductName] = productName,
            [EmailPlaceholders.Issuer] = issuer,
            [EmailPlaceholders.ValidFor] = EmailFormat.Duration(TimeSpan.FromHours(1), language),
            [EmailPlaceholders.ChangedAt] = EmailFormat.Time(now, language),
            [EmailPlaceholders.ResetAt] = EmailFormat.Time(now, language),
            [EmailPlaceholders.OldEmail] = "ada.old@example.com",
            [EmailPlaceholders.PasswordResetLink] = issuer + RegistrationLink.ForgotPasswordPath
        };

        return definition.Placeholders.ToDictionary(placeholder => placeholder.Name, placeholder => all[placeholder.Name], StringComparer.Ordinal);
    }

    /// <summary>
    ///     The offered language an administrator asks for, or the default language.
    /// </summary>
    /// <param name="languages">The offered languages.</param>
    /// <param name="language">The requested language, or null.</param>
    /// <returns>The offered language, as it is spelled in the settings.</returns>
    /// <exception cref="DomainValidationException">Thrown when the language is not offered.</exception>
    public static string ResolveLanguage(SupportedLanguages languages, string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return languages.Default;
        }

        return languages.All.FirstOrDefault(offered => string.Equals(offered, language.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new DomainValidationException(
                $"The language '{language}' is not offered. Offered: {string.Join(", ", languages.All)}.",
                nameof(language));
    }
}
