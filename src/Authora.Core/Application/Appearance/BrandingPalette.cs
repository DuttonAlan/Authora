// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;
using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Application.Appearance;

/// <summary>
///     The colors of one appearance (light or dark) of the sign-in and account pages.
/// </summary>
/// <param name="Background">The page background.</param>
/// <param name="Surface">Fields and buttons.</param>
/// <param name="Surface2">Secondary surfaces, e.g. code blocks and hovered buttons.</param>
/// <param name="Text">The text.</param>
/// <param name="Muted">Secondary text.</param>
/// <param name="Border">Lines between sections.</param>
/// <param name="BorderStrong">Borders of fields and buttons.</param>
/// <param name="Accent">Buttons, links and focus rings.</param>
/// <param name="AccentHover">The accent of a hovered button.</param>
/// <param name="AccentSoft">A light tint of the accent, e.g. around a focused field.</param>
/// <param name="OnAccent">Text on the accent.</param>
/// <param name="Ok">Text of a success message or an "On" state.</param>
/// <param name="OkSoft">The background of a success message.</param>
/// <param name="Bad">Text of an error.</param>
/// <param name="BadSoft">The background of an error.</param>
/// <param name="Warn">Text of a warning.</param>
/// <param name="WarnSoft">The background of a warning.</param>
public sealed record ThemeColors(
    RgbColor Background,
    RgbColor Surface,
    RgbColor Surface2,
    RgbColor Text,
    RgbColor Muted,
    RgbColor Border,
    RgbColor BorderStrong,
    RgbColor Accent,
    RgbColor AccentHover,
    RgbColor AccentSoft,
    RgbColor OnAccent,
    RgbColor Ok,
    RgbColor OkSoft,
    RgbColor Bad,
    RgbColor BadSoft,
    RgbColor Warn,
    RgbColor WarnSoft);

/// <summary>
///     The light and the dark colors derived from the accent color and the neutral tone of a Branding.
/// </summary>
/// <param name="Light">The colors of the light appearance.</param>
/// <param name="Dark">The colors of the dark appearance.</param>
public sealed record BrandingPalette(ThemeColors Light, ThemeColors Dark)
{
    /// <summary>
    ///     The contrast the accent of the dark appearance reaches at least with its background.
    /// </summary>
    public const double DarkAccentContrast = 7;

    /// <summary>
    ///     Derives the colors. The accent is used as it is in the light appearance, which the Branding guarantees to
    ///     contrast with white; for the dark appearance it is lightened until it contrasts with the dark background.
    /// </summary>
    /// <param name="accent">The accent color.</param>
    /// <param name="tone">The neutral tone.</param>
    /// <returns>The palette.</returns>
    public static BrandingPalette Create(RgbColor accent, NeutralTone tone)
    {
        var (light, dark) = Neutrals(tone);

        var lightColors = new ThemeColors(
            light.Background,
            light.Surface,
            light.Surface2,
            light.Text,
            light.Muted,
            light.Border,
            light.BorderStrong,
            accent,
            accent.Mix(RgbColor.Black, 0.15),
            accent.Mix(RgbColor.White, 0.88),
            RgbColor.White,
            new RgbColor(0x0d, 0x6b, 0x63),
            new RgbColor(0xe3, 0xf3, 0xf0),
            new RgbColor(0xb4, 0x23, 0x18),
            new RgbColor(0xfd, 0xec, 0xea),
            new RgbColor(0x94, 0x54, 0x0a),
            new RgbColor(0xfc, 0xf1, 0xde));

        var darkAccent = Lighten(accent, dark.Surface);

        var darkColors = new ThemeColors(
            dark.Background,
            dark.Surface,
            dark.Surface2,
            dark.Text,
            dark.Muted,
            dark.Border,
            dark.BorderStrong,
            darkAccent,
            darkAccent.Mix(RgbColor.White, 0.15),
            accent.Mix(dark.Surface, 0.8),
            dark.Background,
            new RgbColor(0x6e, 0xe0, 0xcf),
            new RgbColor(0x14, 0x30, 0x2d),
            new RgbColor(0xff, 0x9b, 0x91),
            new RgbColor(0x3a, 0x1c, 0x1c),
            new RgbColor(0xf3, 0xbd, 0x6a),
            new RgbColor(0x35, 0x28, 0x12));

        return new BrandingPalette(lightColors, darkColors);
    }

    private static RgbColor Lighten(RgbColor accent, RgbColor background)
    {
        for (var amount = 0.0; amount < 1; amount += 0.05)
        {
            var lighter = accent.Mix(RgbColor.White, amount);

            if (lighter.ContrastWith(background) >= DarkAccentContrast)
            {
                return lighter;
            }
        }

        return RgbColor.White;
    }

    private static (NeutralSet Light, NeutralSet Dark) Neutrals(NeutralTone tone)
    {
        return tone switch
        {
            NeutralTone.Neutral => (
                new NeutralSet(Hex(0xf7f7f7), Hex(0xffffff), Hex(0xf1f1f1), Hex(0x1b1b1b), Hex(0x5f5f5f), Hex(0xe3e3e3), Hex(0xcfcfcf)),
                new NeutralSet(Hex(0x111111), Hex(0x1a1a1a), Hex(0x212121), Hex(0xe8e8e8), Hex(0xa8a8a8), Hex(0x2d2d2d), Hex(0x3e3e3e))),
            NeutralTone.Cool => (
                new NeutralSet(Hex(0xf5f7fa), Hex(0xffffff), Hex(0xeef1f5), Hex(0x171b22), Hex(0x5a6270), Hex(0xdfe3ea), Hex(0xc9cfd9)),
                new NeutralSet(Hex(0x0f1217), Hex(0x171b22), Hex(0x1d222a), Hex(0xe6e9ef), Hex(0xa3abb8), Hex(0x29303b), Hex(0x39414e))),
            _ => (
                new NeutralSet(Hex(0xf7f7f4), Hex(0xffffff), Hex(0xf2f2ed), Hex(0x1c1d18), Hex(0x5e5f56), Hex(0xe2e2da), Hex(0xcfcfc5)),
                new NeutralSet(Hex(0x11120f), Hex(0x1a1b17), Hex(0x20211c), Hex(0xe9e9e3), Hex(0xa9aa9e), Hex(0x2d2e28), Hex(0x3e3f37)))
        };
    }

    private static RgbColor Hex(int rgb)
    {
        return new RgbColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    private sealed record NeutralSet(
        RgbColor Background,
        RgbColor Surface,
        RgbColor Surface2,
        RgbColor Text,
        RgbColor Muted,
        RgbColor Border,
        RgbColor BorderStrong);
}
