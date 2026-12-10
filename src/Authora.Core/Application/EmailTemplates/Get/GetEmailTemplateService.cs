// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Appearance;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Localization;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.EmailTemplates.Get;

/// <summary>
///     The Service to get the texts of an email in a language.
/// </summary>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="languages">The offered languages.</param>
/// <param name="brandingCache">The current Branding, for the preview.</param>
/// <param name="oauthOptions">The Issuer, for the placeholder <c>{{issuer}}</c> and the sample link.</param>
/// <param name="timeProvider">The current time, for the sample values.</param>
public sealed class GetEmailTemplateService(
    IEmailTemplateRepository templateRepository,
    SupportedLanguages languages,
    BrandingCache brandingCache,
    IOptions<OAuthOptions> oauthOptions,
    TimeProvider timeProvider)
{
    /// <summary>
    ///     Gets the texts that apply to an email in a language, with the built-in ones and the placeholders.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="language">The language, e.g. <c>de</c>, or null for the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The texts.</returns>
    /// <exception cref="NotFoundException">Thrown when there is no such email.</exception>
    /// <exception cref="DomainValidationException">Thrown when the language is not offered.</exception>
    public async Task<EmailTemplateResponse> ExecuteAsync(string type, string? language = null, CancellationToken cancellationToken = default)
    {
        var definition = Find(type);
        var resolved = EmailTemplateResponses.ResolveLanguage(languages, language);
        var template = await templateRepository.GetAsNoTracking(definition.Type, resolved, cancellationToken);

        return EmailTemplateResponses.Create(
            definition,
            template,
            resolved,
            languages,
            await brandingCache.GetAsync(cancellationToken),
            oauthOptions.Value.Issuer,
            timeProvider.GetUtcNow().UtcDateTime);
    }

    /// <summary>
    ///     Finds an email by its name in the Admin API.
    /// </summary>
    /// <param name="type">The name, e.g. <c>password-reset</c>.</param>
    /// <returns>The email.</returns>
    /// <exception cref="NotFoundException">Thrown when there is no such email.</exception>
    internal static EmailDefinition Find(string type)
        => EmailCatalog.Find(type) ?? throw new NotFoundException($"Email '{type}' was not found.");
}
