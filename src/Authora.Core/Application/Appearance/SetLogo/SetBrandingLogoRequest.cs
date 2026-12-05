// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

namespace Authora.Core.Application.Appearance.SetLogo;

/// <summary>
///     Represents the request to set the logo of the sign-in and account pages.
/// </summary>
/// <param name="Image" example="iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==">
///     The image, Base64-encoded: PNG, JPEG or WebP, at most 256 KiB. SVG is not accepted. The type is recognized from
///     the content.
/// </param>
public sealed record SetBrandingLogoRequest(
    [Required, Base64String, MaxLength(350_000)] string Image);
