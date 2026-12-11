// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Abstractions;

/// <summary>
///     Represents a repository for the <see cref="EmailTemplate"/>s, the texts administrators chose for the emails.
/// </summary>
public interface IEmailTemplateRepository
{
    /// <summary>
    ///     Gets the template of an email in a language, read from the database every time, so a change takes effect at
    ///     once on every instance.
    /// </summary>
    /// <param name="type">The email.</param>
    /// <param name="language">The language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The untracked template, or null if the email uses the built-in texts.</returns>
    public Task<EmailTemplate?> GetAsNoTracking(EmailType type, string language, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the templates of an email in several languages with one query, read from the database every time.
    /// </summary>
    /// <param name="type">The email.</param>
    /// <param name="languages">The languages.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The untracked templates that exist, at most one per language.</returns>
    public Task<IReadOnlyList<EmailTemplate>> GetAsNoTracking(EmailType type, IReadOnlyCollection<string> languages, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets all templates, in every language.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The untracked templates.</returns>
    public Task<IReadOnlyList<EmailTemplate>> GetAllAsNoTracking(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the template of an email in a language to change or remove it.
    /// </summary>
    /// <param name="type">The email.</param>
    /// <param name="language">The language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The tracked template, or null if there is none.</returns>
    public Task<EmailTemplate?> GetForUpdate(EmailType type, string language, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Adds a template.
    /// </summary>
    /// <param name="template">The new template.</param>
    public void Add(EmailTemplate template);

    /// <summary>
    ///     Removes a template, so the email uses the built-in texts again.
    /// </summary>
    /// <param name="template">The tracked template.</param>
    public void Remove(EmailTemplate template);

    /// <summary>
    ///     Saves the changes.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the changes are saved.</returns>
    public Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
