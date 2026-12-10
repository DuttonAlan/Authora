// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Localization;

/// <summary>
///     The languages Authora offers, see <see cref="LocalizationOptions"/>, and the matching of requested languages
///     (BCP 47 tags such as <c>de-AT</c>) to them.
/// </summary>
public sealed class SupportedLanguages
{
    /// <summary>
    ///     Creates the list from the settings.
    /// </summary>
    /// <param name="options">The settings, validated by <see cref="LocalizationOptionsValidator"/>.</param>
    public SupportedLanguages(IOptions<LocalizationOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var settings = options.Value;
        var configured = settings.Languages.Count > 0 ? settings.Languages : LocalizationOptions.AvailableLanguages;

        // In the spelling of AvailableLanguages, whatever the case in the configuration.
        All = [.. configured.Select(language => LocalizationOptions.AvailableLanguages.First(
            available => string.Equals(available, language, StringComparison.OrdinalIgnoreCase)))];
        Default = All.First(language => string.Equals(language, settings.DefaultLanguage, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     The offered languages, in the order of the settings.
    /// </summary>
    public IReadOnlyList<string> All { get; }

    /// <summary>
    ///     The language used when no offered one is asked for.
    /// </summary>
    public string Default { get; }

    /// <summary>
    ///     Finds the offered language for a requested one: the same tag, or the one it is a variant of, e.g. <c>de</c>
    ///     for <c>de-AT</c>. Case is ignored.
    /// </summary>
    /// <param name="language">The requested language, or null.</param>
    /// <returns>The offered language, or null if there is none.</returns>
    public string? Match(string? language)
    {
        var tag = language?.Trim();

        while (!string.IsNullOrEmpty(tag))
        {
            var match = All.FirstOrDefault(offered => string.Equals(offered, tag, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                return match;
            }

            var end = tag.LastIndexOf('-');
            tag = end > 0 ? tag[..end] : null;
        }

        return null;
    }

    /// <summary>
    ///     Finds the offered language for the first requested one that has one, e.g. for the space-separated
    ///     <c>ui_locales</c> of OpenID Connect.
    /// </summary>
    /// <param name="languages">The requested languages, in order of preference.</param>
    /// <returns>The offered language, or null if none of them is offered.</returns>
    public string? MatchFirst(IEnumerable<string> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);

        return languages.Select(Match).FirstOrDefault(match => match is not null);
    }

    /// <summary>
    ///     The offered language for a requested one, or the <see cref="Default"/>.
    /// </summary>
    /// <param name="language">The requested language, or null.</param>
    /// <returns>An offered language.</returns>
    public string Resolve(string? language) => Match(language) ?? Default;
}
