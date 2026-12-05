// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Appearance.RemoveLogo;

/// <summary>
///     The Service to remove the logo of the sign-in and account pages.
/// </summary>
/// <param name="brandingRepository">An Instance of a IBrandingRepository to change the Branding.</param>
/// <param name="brandingCache">The cache of the pages, which is cleared after the change.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class RemoveBrandingLogoService(
    IBrandingRepository brandingRepository,
    BrandingCache brandingCache,
    IAuditLog auditLog,
    ILogger<RemoveBrandingLogoService> logger)
{
    /// <summary>
    ///     Removes the logo, so the product name is shown alone. Removing a logo that is not set also succeeds.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the logo is removed.</returns>
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var branding = await brandingRepository.GetBranding(cancellationToken);

        if (branding?.Logo is null)
        {
            return;
        }

        branding.RemoveLogo();

        auditLog.Record(AuditEntry.ForBranding(AuditEventTypes.Branding.LogoRemoved));

        await brandingRepository.SaveChangesAsync(cancellationToken);
        brandingCache.Invalidate();

        logger.BrandingLogoRemoved();
    }
}
