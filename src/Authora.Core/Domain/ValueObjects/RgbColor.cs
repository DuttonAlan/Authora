// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.ValueObjects;

/// <summary>
///     An opaque color in sRGB, written as <c>#rrggbb</c>. Immutable and compared by value.
/// </summary>
/// <param name="Red">The red channel, 0 to 255.</param>
/// <param name="Green">The green channel, 0 to 255.</param>
/// <param name="Blue">The blue channel, 0 to 255.</param>
public readonly record struct RgbColor(byte Red, byte Green, byte Blue)
{
    /// <summary>
    ///     White, <c>#ffffff</c>.
    /// </summary>
    public static readonly RgbColor White = new(255, 255, 255);

    /// <summary>
    ///     Black, <c>#000000</c>.
    /// </summary>
    public static readonly RgbColor Black = new(0, 0, 0);

    /// <summary>
    ///     Parses a color written as <c>#rrggbb</c>, case-insensitive.
    /// </summary>
    /// <param name="value">The color.</param>
    /// <returns>The color.</returns>
    /// <exception cref="DomainValidationException">Thrown when the value is not written as <c>#rrggbb</c>.</exception>
    public static RgbColor Parse(string? value)
    {
        if (!TryParse(value, out var color))
        {
            throw new DomainValidationException("A color must be written as #rrggbb, e.g. #3451b2.", nameof(value));
        }

        return color;
    }

    /// <summary>
    ///     Parses a color written as <c>#rrggbb</c>, case-insensitive.
    /// </summary>
    /// <param name="value">The color.</param>
    /// <param name="color">The color, if the value is valid.</param>
    /// <returns>True if the value is a valid color.</returns>
    public static bool TryParse(string? value, out RgbColor color)
    {
        color = default;
        var trimmed = value?.Trim();

        if (trimmed is not { Length: 7 } || trimmed[0] != '#'
            || !int.TryParse(trimmed.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
        {
            return false;
        }

        color = new RgbColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        return true;
    }

    /// <summary>
    ///     The relative luminance of the color as defined by WCAG 2, from 0 (black) to 1 (white).
    /// </summary>
    public double RelativeLuminance =>
        (0.2126 * Linearize(Red)) + (0.7152 * Linearize(Green)) + (0.0722 * Linearize(Blue));

    /// <summary>
    ///     The contrast ratio with another color as defined by WCAG 2, from 1 to 21.
    /// </summary>
    /// <param name="other">The other color.</param>
    /// <returns>The contrast ratio.</returns>
    public double ContrastWith(RgbColor other)
    {
        var (lighter, darker) = RelativeLuminance >= other.RelativeLuminance
            ? (RelativeLuminance, other.RelativeLuminance)
            : (other.RelativeLuminance, RelativeLuminance);

        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>
    ///     Mixes the color with another one, channel by channel in sRGB.
    /// </summary>
    /// <param name="other">The other color.</param>
    /// <param name="amount">The share of the other color, from 0 (this color) to 1 (the other color).</param>
    /// <returns>The mixed color.</returns>
    public RgbColor Mix(RgbColor other, double amount)
    {
        var share = Math.Clamp(amount, 0, 1);

        return new RgbColor(
            MixChannel(Red, other.Red, share),
            MixChannel(Green, other.Green, share),
            MixChannel(Blue, other.Blue, share));
    }

    /// <summary>
    ///     Writes the color as <c>#rrggbb</c> in lowercase.
    /// </summary>
    /// <returns>The color, e.g. <c>#3451b2</c>.</returns>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"#{Red:x2}{Green:x2}{Blue:x2}");
    }

    private static byte MixChannel(byte from, byte to, double share)
    {
        return (byte)Math.Round(from + ((to - from) * share), MidpointRounding.AwayFromZero);
    }

    private static double Linearize(byte channel)
    {
        var value = channel / 255.0;

        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
