// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Security.Cryptography;

using Authora.Core.Domain.Exceptions;

namespace Authora.Core.Domain.ValueObjects;

/// <summary>
///     Checks images that administrators upload, e.g. logos, and that Authora serves itself.
/// </summary>
/// <remarks>
///     Only PNG, JPEG and WebP are accepted, recognized from the content rather than a name or a declared type. SVG is
///     not, because it can contain scripts.
/// </remarks>
public static class ImageFile
{
    /// <summary>
    ///     Checks an image and finds its media type.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="maxBytes">The largest allowed size in bytes.</param>
    /// <param name="what">What the image is, for the message, e.g. "The logo".</param>
    /// <param name="paramName">The name of the parameter, for the exception.</param>
    /// <returns>The media type: <c>image/png</c>, <c>image/jpeg</c> or <c>image/webp</c>.</returns>
    /// <exception cref="DomainValidationException">Thrown when the image is empty, too large or of another type.</exception>
    public static string GetContentType(byte[] image, int maxBytes, string what, string paramName)
    {
        ArgumentNullException.ThrowIfNull(image);

        if (image.Length == 0)
        {
            throw new DomainValidationException($"{what} is empty.", paramName);
        }

        if (image.Length > maxBytes)
        {
            throw new DomainValidationException($"{what} must not be larger than {maxBytes / 1024} KiB.", paramName);
        }

        return DetectType(image)
            ?? throw new DomainValidationException($"{what} must be a PNG, JPEG or WebP image.", paramName);
    }

    /// <summary>
    ///     A short hash of an image, added to its address so browsers may cache it for good and still load a new one.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>16 lowercase hexadecimal characters.</returns>
    public static string ComputeVersion(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);

        return Convert.ToHexStringLower(SHA256.HashData(image))[..16];
    }

    private static string? DetectType(ReadOnlySpan<byte> image)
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
