// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Application.Exceptions;
using Authora.Core.Application.Localization;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Account.Profile;

/// <summary>
///     The Service for a signed-in User to choose the language of the pages and emails.
/// </summary>
/// <remarks>
///     Recorded as <see cref="AuditEventTypes.Account.ProfileUpdated"/>, like a change of the name. Applications get
///     the language as the <c>locale</c> claim with the next ID Token or UserInfo request.
/// </remarks>
/// <param name="userRepository">An Instance of a IUserRepository to change the User.</param>
/// <param name="languages">The offered languages.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class UpdateLanguageService(
    IUserRepository userRepository,
    SupportedLanguages languages,
    IAuditLog auditLog,
    ILogger<UpdateLanguageService> logger)
{
    /// <summary>
    ///     Sets the language of the User.
    /// </summary>
    /// <param name="userId">Id of the signed-in User.</param>
    /// <param name="language">One of the offered languages, e.g. <c>de</c>, or null or empty to follow the browser.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns><see langword="true"/> if the language changed, <see langword="false"/> if it stayed the same.</returns>
    /// <exception cref="NotFoundException">Thrown when the User does not exist.</exception>
    /// <exception cref="ConflictException">Thrown when the User can no longer sign in, or was changed by another request at the same time.</exception>
    /// <exception cref="DomainValidationException">Thrown when the language is not offered.</exception>
    public async Task<bool> ExecuteAsync(Guid userId, string? language, CancellationToken cancellationToken = default)
    {
        string? locale = null;

        if (!string.IsNullOrWhiteSpace(language))
        {
            // Only an offered language as it is spelled in the settings, not a variant such as de-AT.
            locale = languages.All.FirstOrDefault(offered => string.Equals(offered, language.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new DomainValidationException("This language is not offered.", nameof(language));
        }

        var user = await userRepository.GetUserById(userId, cancellationToken)
            ?? throw new NotFoundException($"User '{userId}' was not found.");

        if (!user.CanSignIn)
        {
            throw new ConflictException("The User can no longer sign in.");
        }

        if (string.Equals(user.Locale, locale, StringComparison.Ordinal))
        {
            return false;
        }

        user.SetLocale(locale);

        auditLog.Record(AuditEntry.ForUser(AuditEventTypes.Account.ProfileUpdated, user.Id, $"Fields: Language ({locale ?? "browser"})"));

        await userRepository.SaveChangesAsync(cancellationToken);

        logger.ProfileUpdated(user.Id);

        return true;
    }
}
