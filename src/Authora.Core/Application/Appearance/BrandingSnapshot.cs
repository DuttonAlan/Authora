// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;
using System.Text;

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Application.Appearance;

/// <summary>
///     An immutable copy of the Branding for rendering the pages, with its derived colors.
/// </summary>
/// <param name="ProductName">The product name.</param>
/// <param name="AccentColor">The accent color.</param>
/// <param name="NeutralTone">The greys.</param>
/// <param name="CornerStyle">The corners.</param>
/// <param name="ColorScheme">Light, dark or following the system.</param>
/// <param name="Palette">The colors derived from the accent color and the greys.</param>
/// <param name="Logo">The logo, or null.</param>
/// <param name="LogoContentType">The media type of the logo, or null.</param>
/// <param name="Version">
///     A short hash of everything above. Added to the addresses of the stylesheet and the logo, so browsers may cache
///     them for good and still load a changed Branding at once.
/// </param>
public sealed record BrandingSnapshot(
    string ProductName,
    RgbColor AccentColor,
    NeutralTone NeutralTone,
    CornerStyle CornerStyle,
    ColorScheme ColorScheme,
    BrandingPalette Palette,
    ReadOnlyMemory<byte>? Logo,
    string? LogoContentType,
    string Version)
{
    /// <summary>
    ///     Whether a logo is set.
    /// </summary>
    public bool HasLogo => Logo is not null;

    /// <summary>
    ///     Copies a Branding.
    /// </summary>
    /// <param name="branding">The Branding.</param>
    /// <returns>The snapshot.</returns>
    public static BrandingSnapshot From(Branding branding)
    {
        ArgumentNullException.ThrowIfNull(branding);

        var accent = RgbColor.Parse(branding.AccentColor);
        var logo = branding.Logo is null ? (ReadOnlyMemory<byte>?)null : branding.Logo.ToArray();

        return new BrandingSnapshot(
            branding.ProductName,
            accent,
            branding.NeutralTone,
            branding.CornerStyle,
            branding.ColorScheme,
            BrandingPalette.Create(accent, branding.NeutralTone),
            logo,
            branding.LogoContentType,
            ComputeVersion(branding));
    }

    private static string ComputeVersion(Branding branding)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(
            $"{branding.ProductName}\n{branding.AccentColor}\n{branding.NeutralTone}\n{branding.CornerStyle}\n{branding.ColorScheme}\n{branding.LogoContentType}\n"));

        if (branding.Logo is not null)
        {
            hash.AppendData(branding.Logo);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
    }
}
