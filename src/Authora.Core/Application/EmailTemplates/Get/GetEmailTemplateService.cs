// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Appearance;
using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.OAuth;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.EmailTemplates.Get;

/// <summary>
///     The Service to get the texts of an email.
/// </summary>
/// <param name="templateRepository">The repository of the texts administrators chose.</param>
/// <param name="brandingCache">The current Branding, for the preview.</param>
/// <param name="oauthOptions">The Issuer, for the placeholder <c>{{issuer}}</c> and the sample link.</param>
/// <param name="timeProvider">The current time, for the sample values.</param>
public sealed class GetEmailTemplateService(
    IEmailTemplateRepository templateRepository,
    BrandingCache brandingCache,
    IOptions<OAuthOptions> oauthOptions,
    TimeProvider timeProvider)
{
    /// <summary>
    ///     Gets the texts that apply to an email, with the built-in ones and the placeholders.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The texts.</returns>
    /// <exception cref="NotFoundException">Thrown when there is no such email.</exception>
    public async Task<EmailTemplateResponse> ExecuteAsync(string type, CancellationToken cancellationToken = default)
    {
        var definition = Find(type);
        var template = await templateRepository.GetAsNoTracking(definition.Type, EmailTemplate.DefaultLanguage, cancellationToken);

        return EmailTemplateResponses.Create(
            definition,
            template,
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
