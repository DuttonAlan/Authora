// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.EmailTemplates.Get;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.EmailTemplates.Reset;

/// <summary>
///     The Service to reset the texts of an email to the built-in ones.
/// </summary>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="auditLog">The audit log to record the reset.</param>
/// <param name="logger">The Logger to record the reset.</param>
public sealed class ResetEmailTemplateService(
    IEmailTemplateRepository templateRepository,
    IAuditLog auditLog,
    ILogger<ResetEmailTemplateService> logger)
{
    /// <summary>
    ///     Removes the texts an administrator chose for an email. Nothing happens if it uses the built-in texts already.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the texts are removed.</returns>
    /// <exception cref="NotFoundException">Thrown when there is no such email.</exception>
    public async Task ExecuteAsync(string type, CancellationToken cancellationToken = default)
    {
        var definition = GetEmailTemplateService.Find(type);
        var template = await templateRepository.GetForUpdate(definition.Type, EmailTemplate.DefaultLanguage, cancellationToken);

        if (template is null)
        {
            return;
        }

        templateRepository.Remove(template);

        auditLog.Record(AuditEntry.ForEmailTemplate(AuditEventTypes.EmailTemplates.Reset, definition.Slug));

        await templateRepository.SaveChangesAsync(cancellationToken);

        logger.EmailTemplateReset(definition.Slug);
    }
}
