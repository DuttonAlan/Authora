// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Domain.ValueObjects;

namespace Authora.Core.Domain.Entities;

/// <summary>
///     The logo of a Client, shown with its name on the sign-in and consent pages (like <c>logo_uri</c> of RFC 7591).
/// </summary>
/// <remarks>
///     Kept apart from the Client, so loading a Client does not load its image. Authora serves the image itself,
///     because the pages may not load images from other sites. Deleted with its Client.
/// </remarks>
public sealed class ClientLogo
{
    /// <summary>
    ///     Maximum size of a logo in bytes: 256 KiB.
    /// </summary>
    public const int MaxBytes = 256 * 1024;

    /// <summary>
    ///     Used by EF Core to materialize the logo from the database.
    /// </summary>
    private ClientLogo()
    {
    }

    /// <summary>
    ///     Id of the Client the logo belongs to, also the Id of the logo.
    /// </summary>
    public Guid ClientId { get; private set; }

    /// <summary>
    ///     The image.
    /// </summary>
    public byte[] Image { get; private set; } = null!;

    /// <summary>
    ///     The media type of the image: <c>image/png</c>, <c>image/jpeg</c> or <c>image/webp</c>.
    /// </summary>
    public string ContentType { get; private set; } = null!;

    /// <summary>
    ///     A short hash of the image, added to its address, see <see cref="ImageFile.ComputeVersion(byte[])"/>.
    /// </summary>
    public string Version { get; private set; } = null!;

    /// <summary>
    ///     Point in time (UTC) when the logo was first set.
    /// </summary>
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    ///     Point in time (UTC) when the logo was last replaced, or <see langword="null"/> if it never was.
    /// </summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>
    ///     Creates the logo of a Client.
    /// </summary>
    /// <param name="clientId">Id of the Client.</param>
    /// <param name="image">The image: PNG, JPEG or WebP, at most <see cref="MaxBytes"/>.</param>
    /// <returns>The logo.</returns>
    /// <exception cref="Exceptions.DomainValidationException">Thrown when the image is empty, too large or of another type.</exception>
    public static ClientLogo Create(Guid clientId, byte[] image)
    {
        var logo = new ClientLogo { ClientId = clientId };
        logo.Replace(image);

        return logo;
    }

    /// <summary>
    ///     Replaces the image.
    /// </summary>
    /// <param name="image">The new image: PNG, JPEG or WebP, at most <see cref="MaxBytes"/>.</param>
    /// <exception cref="Exceptions.DomainValidationException">Thrown when the image is empty, too large or of another type.</exception>
    public void Replace(byte[] image)
    {
        ContentType = ImageFile.GetContentType(image, MaxBytes, "The logo", nameof(image));
        Image = image;
        Version = ImageFile.ComputeVersion(image);
    }
}
