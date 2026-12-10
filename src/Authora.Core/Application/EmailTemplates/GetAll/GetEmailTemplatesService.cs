// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Email;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.EmailTemplates.GetAll;

/// <summary>
///     The Service to list the emails Authora sends.
/// </summary>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
public sealed class GetEmailTemplatesService(IEmailTemplateRepository templateRepository)
{
    /// <summary>
    ///     Lists every email, whether its texts were changed or not.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The emails.</returns>
    public async Task<IReadOnlyList<EmailTemplateSummaryResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var templates = (await templateRepository.GetAllAsNoTracking(EmailTemplate.DefaultLanguage, cancellationToken))
            .ToDictionary(template => template.Type);

        return [.. EmailCatalog.All.Select(definition => EmailTemplateResponses.Summary(definition, templates.GetValueOrDefault(definition.Type)))];
    }
}
