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
/// <param name="Layout" example="Centered">The layout of the sign-in, consent and sign-out pages.</param>
/// <param name="Design" example="Default">The design of the admin interface and of the sign-in, consent and account pages.</param>
/// <param name="BackgroundPattern" example="None">The pattern behind the content of the admin interface and of the pages.</param>
/// <param name="ShowSignInTarget" example="true">Whether the sign-in and two-step verification pages name the application the User signs in to.</param>
/// <param name="PrivacyUrl" example="https://example.com/privacy">The privacy policy linked at the bottom of every page, or null.</param>
/// <param name="TermsUrl" example="https://example.com/terms">The terms of use linked at the bottom of every page, or null.</param>
/// <param name="SupportUrl" example="mailto:help@example.com">Where Users get help, linked at the bottom of every page, or null.</param>
/// <param name="LogoContentType" example="image/png">The media type of the logo, or null if no logo is set.</param>
/// <param name="LogoUrl" example="/branding/logo?v=3f2a9c1d0b7e4a65">The address of the logo, or null if no logo is set.</param>
/// <param name="BackgroundContentType" example="image/jpeg">The media type of the background image, or null if none is set.</param>
/// <param name="BackgroundUrl" example="/branding/background?v=3f2a9c1d0b7e4a65">The address of the background image, or null if none is set.</param>
/// <param name="ModifiedAt">Point in time (UTC) of the last change, or null if the defaults were never changed.</param>
public sealed record GetBrandingResponse(
    string ProductName,
    string AccentColor,
    NeutralTone NeutralTone,
    CornerStyle CornerStyle,
    ColorScheme ColorScheme,
    PageLayout Layout,
    PageDesign Design,
    BackgroundPattern BackgroundPattern,
    bool ShowSignInTarget,
    string? PrivacyUrl,
    string? TermsUrl,
    string? SupportUrl,
    string? LogoContentType,
    string? LogoUrl,
    string? BackgroundContentType,
    string? BackgroundUrl,
    DateTime? ModifiedAt);
