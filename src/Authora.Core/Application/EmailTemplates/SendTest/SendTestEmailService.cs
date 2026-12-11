// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Appearance;
using Authora.Core.Application.Email;
using Authora.Core.Application.EmailTemplates.Get;
using Authora.Core.Application.EmailTemplates.Update;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Localization;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;
using Authora.Core.Telemetry;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Authora.Core.Application.EmailTemplates.SendTest;

/// <summary>
///     The Service to send an email with sample values to the signed-in User, to see it in a real mail client.
/// </summary>
/// <remarks>
///     The email goes only to the caller's own address, so it cannot be used to send texts to others. It contains a
///     link to the sign-in page or the code <c>123456</c>, never a working token. Not recorded in the audit log, as it
///     changes nothing.
/// </remarks>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="languages">The offered languages.</param>
/// <param name="userRepository">Loads the caller, who receives the email.</param>
/// <param name="actorAccessor">Provides the caller of the request.</param>
/// <param name="emailSender">Sends the email.</param>
/// <param name="brandingCache">The current Branding.</param>
/// <param name="oauthOptions">The Issuer, for the placeholder <c>{{issuer}}</c> and the sample link.</param>
/// <param name="timeProvider">The current time, for the sample values.</param>
/// <param name="logger">The Logger to record the email.</param>
public sealed class SendTestEmailService(
    IEmailTemplateRepository templateRepository,
    SupportedLanguages languages,
    IUserRepository userRepository,
    IAuditActorAccessor actorAccessor,
    IEmailSender emailSender,
    BrandingCache brandingCache,
    IOptions<OAuthOptions> oauthOptions,
    TimeProvider timeProvider,
    ILogger<SendTestEmailService> logger)
{
    /// <summary>
    ///     The prefix of the subject of a test email.
    /// </summary>
    public const string SubjectPrefix = "[Test] ";

    /// <summary>
    ///     Sends a test of an email to the caller.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="request">Texts to try before saving them, or null for the texts a recipient with the language gets now, see <see cref="EmailComposer"/>.</param>
    /// <param name="language">The language of the texts, e.g. <c>de</c>, or null for the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the mail server accepted the email.</returns>
    /// <exception cref="NotFoundException">Thrown when there is no such email.</exception>
    /// <exception cref="DomainValidationException">Thrown when a text is not valid, see <see cref="UpdateEmailTemplateRequest"/>, or the language is not offered.</exception>
    /// <exception cref="ConflictException">Thrown when email delivery is not configured, or the caller is not a User.</exception>
    /// <exception cref="EmailDeliveryException">Thrown when the mail server could not be reached or rejected the email.</exception>
    public async Task ExecuteAsync(
        string type,
        UpdateEmailTemplateRequest? request,
        string? language = null,
        CancellationToken cancellationToken = default)
    {
        var definition = GetEmailTemplateService.Find(type);
        var resolved = EmailTemplateResponses.ResolveLanguage(languages, language);

        EmailTemplate? template;
        var textLanguage = resolved;

        if (request is null)
        {
            // The texts a recipient with this language gets, which can be the changed ones of the default language.
            var templates = await templateRepository.GetAsNoTracking(definition.Type, [resolved, languages.Default], cancellationToken);
            (template, textLanguage) = EmailComposer.Select(templates, resolved, languages.Default);
        }
        else
        {
            template = EmailTemplate.Create(definition.Type, resolved);
            request.ApplyTo(definition, template);
        }

        if (!emailSender.IsEnabled)
        {
            throw new ConflictException($"Email delivery is not configured ('{EmailOptions.SectionName}:{nameof(EmailOptions.Host)}'), so no test email can be sent.");
        }

        var userId = actorAccessor.Current.UserId
            ?? throw new ConflictException("A test email is sent to the signed-in User, and this Access Token has none.");

        var user = await userRepository.GetUserById(userId, cancellationToken)
            ?? throw new ConflictException("A test email is sent to the signed-in User, who no longer exists.");

        var branding = await brandingCache.GetAsync(cancellationToken);
        var issuer = oauthOptions.Value.Issuer;
        var values = EmailTemplateResponses.SampleValues(definition, branding.ProductName, issuer, timeProvider.GetUtcNow().UtcDateTime, textLanguage);

        values[EmailPlaceholders.UserFirstName] = user.FirstName;
        values[EmailPlaceholders.UserLastName] = user.LastName;
        values[EmailPlaceholders.UserEmail] = user.Email;

        var content = new EmailContent(
            definition.Type,
            user.Email,
            user.FirstName,
            user.LastName,
            values.ToDictionary(entry => entry.Key, entry => (object?)entry.Value, StringComparer.Ordinal),
            definition.Action == EmailAction.Link ? EmailTemplateResponses.SampleLink(issuer) : null,
            definition.Action == EmailAction.Code ? EmailTemplateResponses.SampleCode : null);

        var message = EmailRenderer.Render(
            definition,
            definition.DefaultsFor(textLanguage).With(template),
            content,
            EmailBranding.From(branding, issuer),
            textLanguage);

        await emailSender.SendAsync(
            message with { Subject = SubjectPrefix + message.Subject, Purpose = AuthoraMetrics.EmailPurposes.Test },
            cancellationToken);

        logger.TestEmailSent(definition.Slug, user.Id);
    }
}
