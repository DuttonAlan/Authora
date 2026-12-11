// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Options;

namespace Authora.Core.Application.Localization;

/// <summary>
///     Validates the <see cref="LocalizationOptions"/> at startup.
/// </summary>
public sealed class LocalizationOptionsValidator : IValidateOptions<LocalizationOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, LocalizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        var section = LocalizationOptions.SectionName;
        var available = string.Join(", ", LocalizationOptions.AvailableLanguages);

        foreach (var language in options.Languages)
        {
            if (!LocalizationOptions.AvailableLanguages.Contains(language, StringComparer.OrdinalIgnoreCase))
            {
                failures.Add($"'{section}:{nameof(LocalizationOptions.Languages)}' contains '{language}', which Authora has no translation for. Available: {available}.");
            }
        }

        if (options.Languages.Count != options.Languages.Distinct(StringComparer.OrdinalIgnoreCase).Count())
        {
            failures.Add($"'{section}:{nameof(LocalizationOptions.Languages)}' must not contain a language twice.");
        }

        var offered = options.Languages.Count > 0 ? options.Languages : LocalizationOptions.AvailableLanguages;

        if (!offered.Contains(options.DefaultLanguage, StringComparer.OrdinalIgnoreCase))
        {
            failures.Add(
                $"'{section}:{nameof(LocalizationOptions.DefaultLanguage)}' must be one of the offered languages ({string.Join(", ", offered)}), "
                + $"not '{options.DefaultLanguage}'.");
        }

        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}
