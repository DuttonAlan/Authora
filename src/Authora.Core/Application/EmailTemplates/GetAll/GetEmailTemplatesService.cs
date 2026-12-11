// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Email;
using Authora.Core.Application.Localization;
using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Application.EmailTemplates.GetAll;

/// <summary>
///     The Service to list the emails Authora sends.
/// </summary>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="languages">The offered languages.</param>
public sealed class GetEmailTemplatesService(IEmailTemplateRepository templateRepository, SupportedLanguages languages)
{
    /// <summary>
    ///     Lists every email, whether its texts were changed or not.
    /// </summary>
    /// <param name="language">The language whose changes are shown, e.g. <c>de</c>, or null for the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The emails.</returns>
    /// <exception cref="DomainValidationException">Thrown when the language is not offered.</exception>
    public async Task<IReadOnlyList<EmailTemplateSummaryResponse>> ExecuteAsync(string? language = null, CancellationToken cancellationToken = default)
    {
        var resolved = EmailTemplateResponses.ResolveLanguage(languages, language);
        var templates = (await templateRepository.GetAllAsNoTracking(cancellationToken)).ToLookup(template => template.Type);

        return [.. EmailCatalog.All.Select(definition => EmailTemplateResponses.Summary(definition, [.. templates[definition.Type]], resolved))];
    }
}
