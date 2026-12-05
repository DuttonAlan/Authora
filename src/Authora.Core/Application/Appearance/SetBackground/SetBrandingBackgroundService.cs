// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;
using Authora.Core.Domain.Exceptions;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Appearance.SetBackground;

/// <summary>
///     The Service to set the background image of the Card and Split layouts.
/// </summary>
/// <param name="brandingRepository">An Instance of a IBrandingRepository to change the Branding.</param>
/// <param name="brandingCache">The cache of the pages, which is cleared after the change.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class SetBrandingBackgroundService(
    IBrandingRepository brandingRepository,
    BrandingCache brandingCache,
    IAuditLog auditLog,
    ILogger<SetBrandingBackgroundService> logger)
{
    /// <summary>
    ///     Sets the background image.
    /// </summary>
    /// <param name="request">The request with the image.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the background image is set.</returns>
    /// <exception cref="DomainValidationException">Thrown when the image is not valid Base64, too large or not a PNG, JPEG or WebP image.</exception>
    public async Task ExecuteAsync(SetBrandingBackgroundRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        byte[] image;

        try
        {
            image = Convert.FromBase64String(request.Image);
        }
        catch (FormatException)
        {
            throw new DomainValidationException("The background image must be Base64-encoded.", nameof(request.Image));
        }

        var branding = await brandingRepository.GetBranding(cancellationToken);

        if (branding is null)
        {
            branding = Branding.CreateDefault();
            brandingRepository.AddBranding(branding);
        }

        branding.SetBackground(image);

        auditLog.Record(AuditEntry.ForBranding(
            AuditEventTypes.Branding.BackgroundChanged,
            string.Create(CultureInfo.InvariantCulture, $"{branding.BackgroundContentType}, {image.Length} bytes")));

        await brandingRepository.SaveChangesAsync(cancellationToken);
        brandingCache.Invalidate();

        logger.BrandingBackgroundChanged(branding.BackgroundContentType!, image.Length);
    }
}
