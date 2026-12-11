// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Appearance;
using Authora.Core.Application.Audit;
using Authora.Core.Application.EmailTemplates.Get;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Localization;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.EmailTemplates.Update;

/// <summary>
///     The Service to change the texts of an email.
/// </summary>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="languages">The offered languages.</param>
/// <param name="brandingCache">The current Branding, for the response.</param>
/// <param name="oauthOptions">The Issuer, for the response.</param>
/// <param name="timeProvider">The current time, for the response.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class UpdateEmailTemplateService(
    IEmailTemplateRepository templateRepository,
    SupportedLanguages languages,
    BrandingCache brandingCache,
    IOptions<OAuthOptions> oauthOptions,
    TimeProvider timeProvider,
    IAuditLog auditLog,
    ILogger<UpdateEmailTemplateService> logger)
{
    private const string Shortened = "… (shortened)";

    /// <summary>
    ///     Replaces the texts of an email in a language. They apply to the next email sent, on every instance.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="request">The new texts.</param>
    /// <param name="language">The language, e.g. <c>de</c>, or null for the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The texts that apply now.</returns>
    /// <exception cref="NotFoundException">Thrown when there is no such email.</exception>
    /// <exception cref="DomainValidationException">Thrown when a text is not valid, see <see cref="UpdateEmailTemplateRequest"/>, or the language is not offered.</exception>
    public async Task<EmailTemplateResponse> ExecuteAsync(
        string type,
        UpdateEmailTemplateRequest request,
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var definition = GetEmailTemplateService.Find(type);
        var resolved = EmailTemplateResponses.ResolveLanguage(languages, language);
        var template = await templateRepository.GetForUpdate(definition.Type, resolved, cancellationToken);
        var isNew = template is null;

        template ??= EmailTemplate.Create(definition.Type, resolved);

        // Compared before they are set; a new template without texts changes nothing, so it is not saved.
        var changed = !template.HasTexts(request.Subject, request.Intro, request.ButtonText, request.Outro);

        // Checked even when nothing changes, so invalid texts are always rejected.
        request.ApplyTo(definition, template);

        if (changed)
        {
            if (isNew)
            {
                templateRepository.Add(template);
            }

            auditLog.Record(AuditEntry.ForEmailTemplate(AuditEventTypes.EmailTemplates.Updated, definition.Slug, Describe(template)));

            await templateRepository.SaveChangesAsync(cancellationToken);

            logger.EmailTemplateUpdated(definition.Slug);
        }

        return EmailTemplateResponses.Create(
            definition,
            isNew && !changed ? null : template,
            resolved,
            languages,
            await brandingCache.GetAsync(cancellationToken),
            oauthOptions.Value.Issuer,
            timeProvider.GetUtcNow().UtcDateTime);
    }

    /// <summary>
    ///     Lists the texts for the audit log, shortened visibly to <see cref="AuditEvent.DetailsMaxLength"/>.
    /// </summary>
    private static string Describe(EmailTemplate template)
    {
        static string Text(string? value) => value is null ? "built-in" : $"'{value.Replace("\n", "\\n", StringComparison.Ordinal)}'";

        var details = $"Language {template.Language}, subject {Text(template.Subject)}, button {Text(template.ButtonText)}, intro {Text(template.Intro)}, outro {Text(template.Outro)}";

        return details.Length <= AuditEvent.DetailsMaxLength
            ? details
            : string.Concat(details.AsSpan(0, AuditEvent.DetailsMaxLength - Shortened.Length), Shortened);
    }
}
