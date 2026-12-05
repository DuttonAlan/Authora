// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Domain.Enums;
using Authora.Core.Domain.Exceptions;
using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     The appearance of the sign-in and account pages: the product name, the logo and the colors. There is one for
///     the whole server, with the Id <see cref="SingletonId"/>; until an administrator changes it, the defaults of
///     <see cref="CreateDefault"/> apply.
/// </summary>
/// <remarks>
///     The administrator chooses from guarded options instead of writing CSS, so the pages stay readable and keep
///     working across updates: the accent color must contrast with white text, and the logo must be a small PNG, JPEG
///     or WebP image. SVG is not accepted, because it can contain scripts.
/// </remarks>
public sealed class Branding
{
    /// <summary>
    ///     The Id of the only Branding.
    /// </summary>
    public static readonly Guid SingletonId = new("00000000-0000-0000-0000-000000000001");

    /// <summary>
    ///     The product name until an administrator changes it.
    /// </summary>
    public const string DefaultProductName = "Authora";

    /// <summary>
    ///     The accent color until an administrator changes it: Authora's indigo, the color of its logo.
    /// </summary>
    public const string DefaultAccentColor = "#3451b2";

    /// <summary>
    ///     Maximum length of the product name.
    /// </summary>
    public const int ProductNameMaxLength = 60;

    /// <summary>
    ///     The contrast the accent color must reach with white (WCAG 2, AA for normal text), because buttons show white
    ///     text on it and links show it on white.
    /// </summary>
    public const double MinimumAccentContrast = 4.5;

    /// <summary>
    ///     Maximum size of the logo in bytes: 256 KiB.
    /// </summary>
    public const int LogoMaxBytes = 256 * 1024;

    /// <summary>
    ///     Used by EF Core to materialize the Branding from the database.
    /// </summary>
    private Branding()
    {
    }

    /// <summary>
    ///     Id of the Branding, always <see cref="SingletonId"/>.
    /// </summary>
    public Guid Id { get; private set; } = SingletonId;

    /// <summary>
    ///     The name shown at the top of every page and in the title of the browser tab instead of "Authora".
    /// </summary>
    public string ProductName { get; private set; } = DefaultProductName;

    /// <summary>
    ///     The accent color of buttons, links and focus rings, as <c>#rrggbb</c>. The colors for the dark appearance and
    ///     for hovering are derived from it.
    /// </summary>
    public string AccentColor { get; private set; } = DefaultAccentColor;

    /// <summary>
    ///     The greys of the pages.
    /// </summary>
    public NeutralTone NeutralTone { get; private set; } = NeutralTone.Cool;

    /// <summary>
    ///     How round the corners are.
    /// </summary>
    public CornerStyle CornerStyle { get; private set; } = CornerStyle.Rounded;

    /// <summary>
    ///     Whether the pages are light, dark or follow the system.
    /// </summary>
    public ColorScheme ColorScheme { get; private set; } = ColorScheme.System;

    /// <summary>
    ///     The logo image, or null if the product name is shown alone. Set via <see cref="SetLogo(byte[])"/>.
    /// </summary>
    public byte[]? Logo { get; private set; }

    /// <summary>
    ///     The media type of the <see cref="Logo"/>: <c>image/png</c>, <c>image/jpeg</c> or <c>image/webp</c>.
    /// </summary>
    public string? LogoContentType { get; private set; }

    /// <summary>
    ///     Point in time (UTC) when the Branding was first saved.
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    ///     Point in time (UTC) when the Branding was last modified, or <see langword="null"/> if it was never modified.
    /// </summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>
    ///     Creates the Branding with the defaults: "Authora", indigo, cool greys, rounded corners, following the system.
    /// </summary>
    /// <returns>The default Branding.</returns>
    public static Branding CreateDefault()
    {
        return new Branding();
    }

    /// <summary>
    ///     Sets the product name.
    /// </summary>
    /// <param name="productName">The new product name.</param>
    /// <exception cref="DomainValidationException">Thrown when the name is empty or too long.</exception>
    public void SetProductName(string productName)
    {
        DomainValidationException.ThrowIfNullOrWhiteSpace(productName);

        var trimmed = productName.Trim();

        if (trimmed.Length > ProductNameMaxLength)
        {
            throw new DomainValidationException(
                $"Product name must not be longer than {ProductNameMaxLength} characters.",
                nameof(productName));
        }

        ProductName = trimmed;
    }

    /// <summary>
    ///     Sets the accent color.
    /// </summary>
    /// <param name="accentColor">The new accent color as <c>#rrggbb</c>.</param>
    /// <exception cref="DomainValidationException">
    ///     Thrown when the color is not written as <c>#rrggbb</c>, or is too light for white text on it; the message
    ///     suggests a darker shade that is readable.
    /// </exception>
    public void SetAccentColor(string accentColor)
    {
        var color = RgbColor.Parse(accentColor);

        if (color.ContrastWith(RgbColor.White) < MinimumAccentContrast)
        {
            var suggestion = SuggestReadableAccent(color);

            throw new DomainValidationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Accent color {color} is too light: white text on it has a contrast of {color.ContrastWith(RgbColor.White):0.0}:1, at least {MinimumAccentContrast}:1 is needed. A darker shade such as {suggestion} works."),
                nameof(accentColor));
        }

        AccentColor = color.ToString();
    }

    /// <summary>
    ///     Sets the greys, the corners and whether the pages are light or dark.
    /// </summary>
    /// <param name="neutralTone">The greys.</param>
    /// <param name="cornerStyle">The corners.</param>
    /// <param name="colorScheme">Light, dark or following the system.</param>
    /// <exception cref="DomainValidationException">Thrown when a value is not defined.</exception>
    public void SetStyle(NeutralTone neutralTone, CornerStyle cornerStyle, ColorScheme colorScheme)
    {
        if (!Enum.IsDefined(neutralTone) || !Enum.IsDefined(cornerStyle) || !Enum.IsDefined(colorScheme))
        {
            throw new DomainValidationException("Neutral tone, corner style or color scheme is not supported.");
        }

        NeutralTone = neutralTone;
        CornerStyle = cornerStyle;
        ColorScheme = colorScheme;
    }

    /// <summary>
    ///     Sets the logo. Its type is recognized from its content, not from a name or a declared type.
    /// </summary>
    /// <param name="image">The image: PNG, JPEG or WebP, at most <see cref="LogoMaxBytes"/>.</param>
    /// <exception cref="DomainValidationException">Thrown when the image is empty, too large or of another type.</exception>
    public void SetLogo(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);

        if (image.Length == 0)
        {
            throw new DomainValidationException("The logo is empty.", nameof(image));
        }

        if (image.Length > LogoMaxBytes)
        {
            throw new DomainValidationException(
                $"The logo must not be larger than {LogoMaxBytes / 1024} KiB.",
                nameof(image));
        }

        LogoContentType = DetectImageType(image)
            ?? throw new DomainValidationException("The logo must be a PNG, JPEG or WebP image.", nameof(image));
        Logo = image;
    }

    /// <summary>
    ///     Removes the logo, so the product name is shown alone.
    /// </summary>
    public void RemoveLogo()
    {
        Logo = null;
        LogoContentType = null;
    }

    /// <summary>
    ///     Finds the lightest shade of a color that is dark enough for <see cref="MinimumAccentContrast"/>.
    /// </summary>
    /// <param name="color">The color that is too light.</param>
    /// <returns>The readable shade.</returns>
    public static RgbColor SuggestReadableAccent(RgbColor color)
    {
        for (var amount = 0.05; amount < 1; amount += 0.05)
        {
            var darker = color.Mix(RgbColor.Black, amount);

            if (darker.ContrastWith(RgbColor.White) >= MinimumAccentContrast)
            {
                return darker;
            }
        }

        return RgbColor.Black;
    }

    private static string? DetectImageType(ReadOnlySpan<byte> image)
    {
        if (image.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "image/png";
        }

        if (image.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }

        // RIFF, then the size in four bytes, then WEBP.
        if (image.Length >= 12 && image.StartsWith("RIFF"u8) && image[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }

        return null;
    }
}
