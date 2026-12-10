// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Appearance;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Email;

/// <summary>
///     Turns the content of an email into the email to send, with the texts an administrator chose, or the built-in
///     ones, and the current Branding.
/// </summary>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="brandingCache">The current Branding.</param>
/// <param name="oauthOptions">The Issuer, for the logo and the placeholder <c>{{issuer}}</c>.</param>
public sealed class EmailComposer(
    IEmailTemplateRepository templateRepository,
    BrandingCache brandingCache,
    IOptions<OAuthOptions> oauthOptions)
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

        return (await LoadAsync(content.Type, cancellationToken)).Render(content);
    }

    /// <summary>
    ///     Loads the texts and the Branding of an email, to render it later. Lets a caller do the same work whether or
    ///     not it sends the email, so the response time does not tell, e.g., whether an account exists.
    /// </summary>
    /// <param name="type">The email.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The loaded email.</returns>
    public async Task<LoadedEmail> LoadAsync(EmailType type, CancellationToken cancellationToken = default)
    {
        var definition = EmailCatalog.Get(type);
        var template = await templateRepository.GetAsNoTracking(type, EmailTemplate.DefaultLanguage, cancellationToken);
        var branding = await brandingCache.GetAsync(cancellationToken);

        return new LoadedEmail(
            definition,
            definition.Defaults.With(template),
            EmailBranding.From(branding, oauthOptions.Value.Issuer),
            EmailTemplate.DefaultLanguage);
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
