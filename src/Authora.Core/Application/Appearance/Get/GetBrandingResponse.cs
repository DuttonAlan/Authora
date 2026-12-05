// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Appearance.Get;

/// <summary>
///     The appearance of the sign-in and account pages.
/// </summary>
/// <param name="ProductName" example="Authora">The name shown at the top of every page and in the browser tab.</param>
/// <param name="AccentColor" example="#3451b2">The accent color of buttons, links and focus rings, as #rrggbb.</param>
/// <param name="NeutralTone" example="Cool">The greys of the pages.</param>
/// <param name="CornerStyle" example="Rounded">How round the corners are.</param>
/// <param name="ColorScheme" example="System">Whether the pages are light, dark or follow the system.</param>
/// <param name="LogoContentType" example="image/png">The media type of the logo, or null if no logo is set.</param>
/// <param name="LogoUrl" example="/branding/logo?v=3f2a9c1d0b7e4a65">The address of the logo, or null if no logo is set.</param>
/// <param name="ModifiedAt">Point in time (UTC) of the last change, or null if the defaults were never changed.</param>
public sealed record GetBrandingResponse(
    string ProductName,
    string AccentColor,
    NeutralTone NeutralTone,
    CornerStyle CornerStyle,
    ColorScheme ColorScheme,
    string? LogoContentType,
    string? LogoUrl,
    DateTime? ModifiedAt);
