// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.EmailTemplates.Get;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Localization;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.EmailTemplates.Reset;

/// <summary>
///     The Service to reset the texts of an email to the built-in ones.
/// </summary>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="languages">The offered languages.</param>
/// <param name="auditLog">The audit log to record the reset.</param>
/// <param name="logger">The Logger to record the reset.</param>
public sealed class ResetEmailTemplateService(
    IEmailTemplateRepository templateRepository,
    SupportedLanguages languages,
    IAuditLog auditLog,
    ILogger<ResetEmailTemplateService> logger)
{
    /// <summary>
    ///     Removes the texts an administrator chose for an email in a language. Nothing happens if it uses the built-in
    ///     texts already.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="language">The language, e.g. <c>de</c>, or null for the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the texts are removed.</returns>
    /// <exception cref="NotFoundException">Thrown when there is no such email.</exception>
    /// <exception cref="DomainValidationException">Thrown when the language is not offered.</exception>
    public async Task ExecuteAsync(string type, string? language = null, CancellationToken cancellationToken = default)
    {
        var definition = GetEmailTemplateService.Find(type);
        var resolved = EmailTemplateResponses.ResolveLanguage(languages, language);
        var template = await templateRepository.GetForUpdate(definition.Type, resolved, cancellationToken);

        if (template is null)
        {
            return;
        }

        templateRepository.Remove(template);

        auditLog.Record(AuditEntry.ForEmailTemplate(AuditEventTypes.EmailTemplates.Reset, definition.Slug, $"Language {resolved}"));

        await templateRepository.SaveChangesAsync(cancellationToken);

        logger.EmailTemplateReset(definition.Slug);
    }
}
