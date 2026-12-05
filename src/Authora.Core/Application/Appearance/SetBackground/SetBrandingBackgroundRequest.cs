// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

namespace Authora.Core.Application.Appearance.SetBackground;

/// <summary>
///     Represents the request to set the background image of the Card and Split layouts.
/// </summary>
/// <param name="Image" example="iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==">
///     The image, Base64-encoded: PNG, JPEG or WebP, at most 1 MiB. SVG is not accepted. The type is recognized from the
///     content.
/// </param>
public sealed record SetBrandingBackgroundRequest(
    [Required, Base64String, MaxLength(1_400_000)] string Image);
