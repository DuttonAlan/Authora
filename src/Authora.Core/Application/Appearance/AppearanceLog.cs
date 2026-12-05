// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Appearance;

/// <summary>
///     Log messages for changes to the Branding.
/// </summary>
internal static partial class AppearanceLog
{
    [LoggerMessage(EventId = 23001, Level = LogLevel.Information, Message = "The Branding was changed: product name {ProductName}, accent color {AccentColor}.")]
    public static partial void BrandingUpdated(this ILogger logger, string productName, string accentColor);

    [LoggerMessage(EventId = 23002, Level = LogLevel.Information, Message = "A logo ({ContentType}, {Size} bytes) was set for the Branding.")]
    public static partial void BrandingLogoChanged(this ILogger logger, string contentType, int size);

    [LoggerMessage(EventId = 23003, Level = LogLevel.Information, Message = "The logo of the Branding was removed.")]
    public static partial void BrandingLogoRemoved(this ILogger logger);

    [LoggerMessage(EventId = 23004, Level = LogLevel.Information, Message = "A background image ({ContentType}, {Size} bytes) was set for the Branding.")]
    public static partial void BrandingBackgroundChanged(this ILogger logger, string contentType, int size);

    [LoggerMessage(EventId = 23005, Level = LogLevel.Information, Message = "The background image of the Branding was removed.")]
    public static partial void BrandingBackgroundRemoved(this ILogger logger);
}
