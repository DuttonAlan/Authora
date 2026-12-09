// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;
using System.Text;

using Authora.Core.Application.Appearance;
using Authora.Core.Domain.Enums;

namespace Authora.Api.Appearance;

/// <summary>
///     Writes the stylesheet with the colors and corners of the Branding, which the pages load before their own.
/// </summary>
/// <remarks>
///     The Content Security Policy of the pages forbids inline styles, so the Branding reaches them as a stylesheet of
///     their own origin. It only sets CSS custom properties, from values the Branding validated, so it cannot change
///     anything else. The sign-in and account pages get all of them; the admin interface the accent and the greys under
///     its own names, so both look alike, but it keeps its corners and always follows the system's appearance.
/// </remarks>
public static class BrandingStylesheet
{
    /// <summary>
    ///     The selector of the sign-in and account pages: the classes of their body.
    /// </summary>
    private const string PagesSelector = ".flow-shell, .account-shell";

    private const string DarkMedia = "@media (prefers-color-scheme: dark)";

    private const string MoreContrastMedia = "@media (prefers-contrast: more)";

    /// <summary>
    ///     The custom property with the design, <c>default</c> or <c>box</c>, which the admin interface reads.
    /// </summary>
    private const string DesignProperty = "--authora-design";

    /// <summary>
    ///     The custom property with the background pattern, <c>none</c> or <c>grid</c>, which the admin interface reads.
    /// </summary>
    private const string PatternProperty = "--authora-pattern";


    /// <summary>
    ///     Writes the stylesheet.
    /// </summary>
    /// <param name="branding">The Branding.</param>
    /// <returns>The CSS.</returns>
    public static string Render(BrandingSnapshot branding)
    {
        ArgumentNullException.ThrowIfNull(branding);

        var light = branding.Palette.Light;
        var dark = branding.Palette.Dark;
        var css = new StringBuilder();

        css.AppendLine("/* The Branding of Authora, generated. Changed in the admin interface under Appearance. */");

        // The admin interface: the accent and the greys, so it looks like the account pages. Light or dark as the
        // system is, whatever the Branding chose for the pages. Its static page cannot be rendered with the design,
        // so it reads the design and the pattern from these properties (js/design.js) and sets <html data-design> and
        // <html data-pattern> itself.
        AppendBlock(css, ":root", [
            .. AdminNeutrals(light),
            .. Accent(light),
            (DesignProperty, DesignValue(branding.Design)),
            (PatternProperty, PatternValue(branding.BackgroundPattern))]);
        css.Append(DarkMedia).AppendLine(" {");
        AppendBlock(css, ":root", [.. AdminNeutrals(dark), .. Accent(dark)]);
        css.AppendLine("}");
        css.Append(MoreContrastMedia).AppendLine(" {");
        AppendBlock(css, ":root", AdminMoreContrast(dark: false));
        css.AppendLine("}");
        css.Append(MoreContrastMedia).AppendLine(" and (prefers-color-scheme: dark) {");
        AppendBlock(css, ":root", AdminMoreContrast(dark: true));
        css.AppendLine("}");

        var radius = string.Create(CultureInfo.InvariantCulture, $"{Radius(branding.CornerStyle)}px");

        // Only Authora's own path with a hexadecimal version, so nothing can break out of url(). It must stay absolute:
        // a url() in a custom property resolves against the stylesheet that uses it (site.css), not this one.
        var backgroundImage = BrandingEndpoints.GetBackgroundUrl(branding) is { } backgroundUrl ? $"url(\"{backgroundUrl}\")" : "none";

        switch (branding.ColorScheme)
        {
            case ColorScheme.Light:
                AppendBlock(css, PagesSelector, [("color-scheme", "light"), ("--radius", radius), ("--background-image", backgroundImage), .. All(light)]);
                AppendMedia(css, MoreContrastMedia, MoreContrast(dark: false));
                break;
            case ColorScheme.Dark:
                AppendBlock(css, PagesSelector, [("color-scheme", "dark"), ("--radius", radius), ("--background-image", backgroundImage), .. All(dark)]);
                AppendMedia(css, MoreContrastMedia, MoreContrast(dark: true));
                break;
            default:
                AppendBlock(css, PagesSelector, [("color-scheme", "light dark"), ("--radius", radius), ("--background-image", backgroundImage), .. All(light)]);
                AppendMedia(css, DarkMedia, All(dark));
                AppendMedia(css, MoreContrastMedia, MoreContrast(dark: false));
                AppendMedia(css, $"{MoreContrastMedia} and (prefers-color-scheme: dark)", MoreContrast(dark: true));
                break;
        }

        return css.ToString();
    }

    /// <summary>
    ///     Stronger secondary text and lines for Users who asked their system for more contrast.
    /// </summary>
    private static IEnumerable<(string Name, string Value)> MoreContrast(bool dark)
    {
        return dark
            ? [("--muted", "#c9ced8"), ("--border", "#4a515e"), ("--border-strong", "#69717f")]
            : [("--muted", "#3d4350"), ("--border", "#b9bfc9"), ("--border-strong", "#8e96a3")];
    }

    private static void AppendMedia(StringBuilder css, string media, IEnumerable<(string Name, string Value)> declarations)
    {
        css.Append(media).AppendLine(" {");
        AppendBlock(css, PagesSelector, declarations);
        css.AppendLine("}");
    }

    /// <summary>
    ///     The name of a design as the pages use it: the value of <c>data-design</c> and of <see cref="DesignProperty"/>.
    /// </summary>
    private static string DesignValue(PageDesign design)
    {
        return design == PageDesign.Box ? "box" : "default";
    }

    /// <summary>
    ///     The name of a background pattern as the pages use it: the value of <c>data-pattern</c> and of
    ///     <see cref="PatternProperty"/>.
    /// </summary>
    private static string PatternValue(BackgroundPattern pattern)
    {
        return pattern == BackgroundPattern.Grid ? "grid" : "none";
    }

    private static int Radius(CornerStyle cornerStyle)
    {
        return cornerStyle switch
        {
            CornerStyle.Sharp => 2,
            CornerStyle.Round => 14,
            _ => 8
        };
    }

    /// <summary>
    ///     The greys under the names of the admin interface (admin.css).
    /// </summary>
    private static IEnumerable<(string Name, string Value)> AdminNeutrals(ThemeColors colors)
    {
        yield return ("--bg", colors.Background.ToString());
        yield return ("--surface", colors.Surface.ToString());
        yield return ("--surface-2", colors.Surface2.ToString());
        yield return ("--text", colors.Text.ToString());
        yield return ("--text-2", colors.Muted.ToString());
        yield return ("--line", colors.Border.ToString());
        yield return ("--line-strong", colors.BorderStrong.ToString());
    }

    /// <summary>
    ///     <see cref="MoreContrast"/> under the names of the admin interface.
    /// </summary>
    private static IEnumerable<(string Name, string Value)> AdminMoreContrast(bool dark)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["--muted"] = "--text-2",
            ["--border"] = "--line",
            ["--border-strong"] = "--line-strong"
        };

        return MoreContrast(dark).Select(declaration => (names[declaration.Name], declaration.Value));
    }

    private static IEnumerable<(string Name, string Value)> Accent(ThemeColors colors)
    {
        yield return ("--accent", colors.Accent.ToString());
        yield return ("--accent-hover", colors.AccentHover.ToString());
        yield return ("--accent-soft", colors.AccentSoft.ToString());
        yield return ("--on-accent", colors.OnAccent.ToString());
    }

    private static IEnumerable<(string Name, string Value)> All(ThemeColors colors)
    {
        yield return ("--background", colors.Background.ToString());
        yield return ("--surface", colors.Surface.ToString());
        yield return ("--surface-2", colors.Surface2.ToString());
        yield return ("--text", colors.Text.ToString());
        yield return ("--muted", colors.Muted.ToString());
        yield return ("--border", colors.Border.ToString());
        yield return ("--border-strong", colors.BorderStrong.ToString());

        foreach (var accent in Accent(colors))
        {
            yield return accent;
        }

        yield return ("--ok", colors.Ok.ToString());
        yield return ("--ok-soft", colors.OkSoft.ToString());
        yield return ("--bad", colors.Bad.ToString());
        yield return ("--bad-soft", colors.BadSoft.ToString());
        yield return ("--warn", colors.Warn.ToString());
        yield return ("--warn-soft", colors.WarnSoft.ToString());
    }

    private static void AppendBlock(StringBuilder css, string selector, IEnumerable<(string Name, string Value)> declarations)
    {
        css.Append(selector).AppendLine(" {");

        foreach (var (name, value) in declarations)
        {
            css.Append("    ").Append(name).Append(": ").Append(value).AppendLine(";");
        }

        css.AppendLine("}");
    }
}
