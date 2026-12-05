// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;

namespace Authora.Core.Application.Appearance.Update;

/// <summary>
///     Represents the request to change the appearance of the sign-in and account pages. The logo is set separately.
/// </summary>
/// <param name="ProductName" example="Acme Login">The name shown at the top of every page and in the browser tab.</param>
/// <param name="AccentColor" example="#3451b2">
///     The accent color as #rrggbb. White text on it must reach a contrast of 4.5:1; a lighter color is rejected with a
///     readable suggestion.
/// </param>
/// <param name="NeutralTone" example="Cool">The greys of the pages: Warm, Neutral or Cool.</param>
/// <param name="CornerStyle" example="Rounded">How round the corners are: Sharp, Rounded or Round.</param>
/// <param name="ColorScheme" example="System">Whether the pages are light, dark or follow the system: System, Light or Dark.</param>
public sealed record UpdateBrandingRequest(
    [Required, StringLength(Branding.ProductNameMaxLength, MinimumLength = 1)] string ProductName,
    [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string AccentColor,
    NeutralTone NeutralTone,
    CornerStyle CornerStyle,
    ColorScheme ColorScheme);
