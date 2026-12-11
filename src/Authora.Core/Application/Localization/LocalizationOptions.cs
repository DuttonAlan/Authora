// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Localization;

/// <summary>
///     The languages of the sign-in, consent and account pages and of the emails.
/// </summary>
public sealed class LocalizationOptions
{
    /// <summary>
    ///     Name of the configuration section.
    /// </summary>
    public const string SectionName = "Authora:Localization";

    /// <summary>
    ///     The languages Authora ships translations for, as BCP 47 tags. Another language needs its resource files
    ///     first.
    /// </summary>
    public static readonly IReadOnlyList<string> AvailableLanguages = ["en", "de"];

    /// <summary>
    ///     The language of a page or email when neither the authorization request, the User nor the browser asks for
    ///     one that is offered. Must be one of <see cref="Languages"/>. Default: <c>en</c>.
    /// </summary>
    public string DefaultLanguage { get; set; } = "en";

    /// <summary>
    ///     The languages offered, out of <see cref="AvailableLanguages"/>. Empty (the default) offers all of them.
    /// </summary>
    public List<string> Languages { get; set; } = [];
}
