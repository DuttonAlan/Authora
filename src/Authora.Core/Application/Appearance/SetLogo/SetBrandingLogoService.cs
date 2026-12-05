// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Appearance.SetLogo;

/// <summary>
///     The Service to set the logo of the sign-in and account pages.
/// </summary>
/// <param name="brandingRepository">An Instance of a IBrandingRepository to change the Branding.</param>
/// <param name="brandingCache">The cache of the pages, which is cleared after the change.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class SetBrandingLogoService(
    IBrandingRepository brandingRepository,
    BrandingCache brandingCache,
    IAuditLog auditLog,
    ILogger<SetBrandingLogoService> logger)
{
    /// <summary>
    ///     Sets the logo.
    /// </summary>
    /// <param name="request">The request with the image.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the logo is set.</returns>
    /// <exception cref="DomainValidationException">Thrown when the image is not valid Base64, too large or not a PNG, JPEG or WebP image.</exception>
    public async Task ExecuteAsync(SetBrandingLogoRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        byte[] image;

        try
        {
            image = Convert.FromBase64String(request.Image);
        }
        catch (FormatException)
        {
            throw new DomainValidationException("The logo must be Base64-encoded.", nameof(request.Image));
        }

        var branding = await brandingRepository.GetBranding(cancellationToken);

        if (branding is null)
        {
            branding = Branding.CreateDefault();
            brandingRepository.AddBranding(branding);
        }

        branding.SetLogo(image);

        auditLog.Record(AuditEntry.ForBranding(
            AuditEventTypes.Branding.LogoChanged,
            string.Create(CultureInfo.InvariantCulture, $"{branding.LogoContentType}, {image.Length} bytes")));

        await brandingRepository.SaveChangesAsync(cancellationToken);
        brandingCache.Invalidate();

        logger.BrandingLogoChanged(branding.LogoContentType!, image.Length);
    }
}
