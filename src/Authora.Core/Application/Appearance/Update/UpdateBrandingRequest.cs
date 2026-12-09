// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Enums;
using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Application.Appearance.Update;

/// <summary>
///     Represents the request to change the appearance of the sign-in and account pages. All values are replaced; the
///     logo and the background image are set separately.
/// </summary>
/// <param name="ProductName" example="Acme Login">The name shown at the top of every page and in the browser tab.</param>
/// <param name="AccentColor" example="#3451b2">
///     The accent color as #rrggbb. White text on it must reach a contrast of 4.5:1; a lighter color is rejected with a
///     readable suggestion.
/// </param>
/// <param name="NeutralTone" example="Cool">The greys of the pages: Warm, Neutral or Cool.</param>
/// <param name="CornerStyle" example="Rounded">How round the corners are: Sharp, Rounded or Round.</param>
/// <param name="ColorScheme" example="System">Whether the pages are light, dark or follow the system: System, Light or Dark.</param>
/// <param name="Layout" example="Centered">The layout of the sign-in, consent and sign-out pages: Centered, Card or Split. Defaults to Centered.</param>
/// <param name="PrivacyUrl" example="https://example.com/privacy">The privacy policy linked at the bottom of every page: an absolute HTTPS link, or null for none.</param>
/// <param name="TermsUrl" example="https://example.com/terms">The terms of use linked at the bottom of every page: an absolute HTTPS link, or null for none.</param>
/// <param name="SupportUrl" example="mailto:help@example.com">Where Users get help, linked at the bottom of every page: an absolute HTTPS link or a mailto: address, or null for none.</param>
/// <param name="ShowSignInTarget" example="true">Whether the sign-in and two-step verification pages name the application the User signs in to. Defaults to true. The consent screen always names it.</param>
/// <param name="Design" example="Default">The design of the admin interface and of the sign-in, consent and account pages: Default or Box. Defaults to Default.</param>
/// <param name="BackgroundPattern" example="None">The pattern behind the content of the admin interface and of the pages: None or Grid. Defaults to None.</param>
public sealed record UpdateBrandingRequest(
    [Required, StringLength(Branding.ProductNameMaxLength, MinimumLength = 1)] string ProductName,
    [Required, RegularExpression("^#[0-9a-fA-F]{6}$")] string AccentColor,
    NeutralTone NeutralTone,
    CornerStyle CornerStyle,
    ColorScheme ColorScheme,
    PageLayout Layout = PageLayout.Centered,
    [StringLength(WebLink.MaxLength)] string? PrivacyUrl = null,
    [StringLength(WebLink.MaxLength)] string? TermsUrl = null,
    [StringLength(WebLink.MaxLength)] string? SupportUrl = null,
    bool ShowSignInTarget = true,
    PageDesign Design = PageDesign.Default,
    BackgroundPattern BackgroundPattern = BackgroundPattern.None);
