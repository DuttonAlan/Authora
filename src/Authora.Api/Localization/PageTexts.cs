// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Api.Localization;

/// <summary>
///     The texts of the sign-in, consent, sign-out and account pages, for <c>IStringLocalizer&lt;PageTexts&gt;</c>.
/// </summary>
/// <remarks>
///     The English text is the key, so English needs no resource file and a missing translation shows the English
///     text. The translations are in <c>PageTexts.&lt;language&gt;.resx</c> next to this class, e.g.
///     <c>PageTexts.de.resx</c>. A text with placeholders uses <c>{0}</c>, <c>{1}</c>, …; one with markup, e.g.
///     <c>&lt;strong&gt;</c>, is rendered with <c>IHtmlLocalizer</c>, which encodes the values but not the text.
/// </remarks>
public sealed class PageTexts
{
    private PageTexts()
    {
    }
}
