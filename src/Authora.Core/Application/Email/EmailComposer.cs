// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Appearance;
using Authora.Core.Application.Localization;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Email;

/// <summary>
///     Turns the content of an email into the email to send, in the language of the recipient, with the texts an
///     administrator chose, or the built-in ones, and the current Branding.
/// </summary>
/// <remarks>
///     The texts are chosen per email as a whole, so an email never mixes languages: the template of the recipient's
///     language if an administrator changed it; otherwise the changed template of the default language; otherwise the
///     built-in texts in the recipient's language.
/// </remarks>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="brandingCache">The current Branding.</param>
/// <param name="oauthOptions">The Issuer, for the logo and the placeholder <c>{{issuer}}</c>.</param>
/// <param name="languages">The offered languages.</param>
public sealed class EmailComposer(
    IEmailTemplateRepository templateRepository,
    BrandingCache brandingCache,
    IOptions<OAuthOptions> oauthOptions,
    SupportedLanguages languages)
{
    /// <summary>
    ///     Builds an email.
    /// </summary>
    /// <param name="content">The content, from <see cref="EmailContents"/>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The email to send.</returns>
    public async Task<EmailMessage> ComposeAsync(EmailContent content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        return (await LoadAsync(content.Type, content.Language, cancellationToken)).Render(content);
    }

    /// <summary>
    ///     Loads the texts and the Branding of an email, to render it later. Lets a caller do the same work whether or
    ///     not it sends the email, so the response time does not tell, e.g., whether an account exists.
    /// </summary>
    /// <param name="type">The email.</param>
    /// <param name="language">The language of the recipient, or null for the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The loaded email.</returns>
    public async Task<LoadedEmail> LoadAsync(EmailType type, string? language, CancellationToken cancellationToken = default)
    {
        var definition = EmailCatalog.Get(type);
        var requested = languages.Resolve(language);

        // One query for both languages, whichever is needed, so every recipient takes the same work.
        var templates = await templateRepository.GetAsNoTracking(type, [requested, languages.Default], cancellationToken);
        var (template, textLanguage) = Select(templates, requested, languages.Default);
        var branding = await brandingCache.GetAsync(cancellationToken);

        return new LoadedEmail(
            definition,
            definition.DefaultsFor(textLanguage).With(template),
            EmailBranding.From(branding, oauthOptions.Value.Issuer),
            textLanguage);
    }

    /// <summary>
    ///     Chooses the template of an email: the changed one of the requested language, else the changed one of the
    ///     default language, else none, which means the built-in texts of the requested language.
    /// </summary>
    /// <param name="templates">The templates of the email in the requested and the default language.</param>
    /// <param name="requested">The requested language, an offered one.</param>
    /// <param name="defaultLanguage">The default language.</param>
    /// <returns>The template or null, and the language of the texts.</returns>
    internal static (EmailTemplate? Template, string Language) Select(
        IReadOnlyCollection<EmailTemplate> templates,
        string requested,
        string defaultLanguage)
    {
        var own = templates.FirstOrDefault(template => template.Language == requested);

        if (own is { IsCustomized: true })
        {
            return (own, requested);
        }

        var fallback = templates.FirstOrDefault(template => template.Language == defaultLanguage);

        return fallback is { IsCustomized: true } ? (fallback, defaultLanguage) : (null, requested);
    }
}

/// <summary>
///     An email whose texts and Branding are loaded, see <see cref="EmailComposer.LoadAsync"/>.
/// </summary>
/// <param name="Definition">The email.</param>
/// <param name="Texts">The texts that apply.</param>
/// <param name="Branding">The parts of the Branding the email shows.</param>
/// <param name="Language">The language of the texts.</param>
public sealed record LoadedEmail(EmailDefinition Definition, EmailTexts Texts, EmailBranding Branding, string Language)
{
    /// <summary>
    ///     Renders the email.
    /// </summary>
    /// <param name="content">The content; its type must be the one loaded.</param>
    /// <returns>The email to send.</returns>
    /// <exception cref="ArgumentException">Thrown when the content is for another email, or lacks its link or code.</exception>
    public EmailMessage Render(EmailContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (content.Type != Definition.Type)
        {
            throw new ArgumentException($"The content is for the email {content.Type}, not {Definition.Type}.", nameof(content));
        }

        return EmailRenderer.Render(Definition, Texts, content, Branding, Language);
    }
}
