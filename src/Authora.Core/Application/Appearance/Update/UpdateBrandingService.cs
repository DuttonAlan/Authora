// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.Globalization;

using Authora.Core.Abstractions;
using Authora.Core.Application.Audit;
using Authora.Core.Domain.Entities;

using Microsoft.Extensions.Logging;

namespace Authora.Core.Application.Appearance.Update;

/// <summary>
///     The Service to change the appearance of the sign-in and account pages.
/// </summary>
/// <param name="brandingRepository">An Instance of a IBrandingRepository to change the Branding.</param>
/// <param name="brandingCache">The cache of the pages, which is cleared after the change.</param>
/// <param name="auditLog">The audit log to record the change.</param>
/// <param name="logger">The Logger to record the change.</param>
public sealed class UpdateBrandingService(
    IBrandingRepository brandingRepository,
    BrandingCache brandingCache,
    IAuditLog auditLog,
    ILogger<UpdateBrandingService> logger)
{
    /// <summary>
    ///     The longest link recorded in full in the audit log; three of them fit into its Details with the rest.
    /// </summary>
    private const int MaxAuditedLinkLength = 200;

    /// <summary>
    ///     Changes the product name, the colors, the corners, the color scheme, the layout, the design, the background pattern and the footer links.
    /// </summary>
    /// <param name="request">The request to change the Branding.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>A Task that completes once the Branding is changed.</returns>
    /// <exception cref="Domain.Exceptions.DomainValidationException">Thrown when a value is invalid, e.g. the accent color is too light.</exception>
    public async Task ExecuteAsync(UpdateBrandingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var branding = await brandingRepository.GetBranding(cancellationToken);

        if (branding is null)
        {
            branding = Branding.CreateDefault();
            brandingRepository.AddBranding(branding);
        }

        branding.SetProductName(request.ProductName);
        branding.SetAccentColor(request.AccentColor);
        branding.SetStyle(request.NeutralTone, request.CornerStyle, request.ColorScheme, request.Layout);
        branding.SetFooterLinks(request.PrivacyUrl, request.TermsUrl, request.SupportUrl);
        branding.SetSignInTargetVisibility(request.ShowSignInTarget);
        branding.SetDesign(request.Design, request.BackgroundPattern);

        auditLog.Record(AuditEntry.ForBranding(
            AuditEventTypes.Branding.Updated,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Product name '{branding.ProductName}', accent {branding.AccentColor}, {branding.NeutralTone} greys, {branding.CornerStyle} corners, color scheme {branding.ColorScheme}, layout {branding.Layout}, design {branding.Design}, pattern {branding.BackgroundPattern}, application {(branding.ShowSignInTarget ? "shown" : "hidden")},privacy {Describe(branding.PrivacyUrl)}, terms {Describe(branding.TermsUrl)}, support {Describe(branding.SupportUrl)}")));

        await brandingRepository.SaveChangesAsync(cancellationToken);
        brandingCache.Invalidate();

        logger.BrandingUpdated(branding.ProductName, branding.AccentColor);
    }

    private static string Describe(string? link)
    {
        return link switch
        {
            null => "none",
            { Length: <= MaxAuditedLinkLength } => $"'{link}'",
            _ => $"'{link[..MaxAuditedLinkLength]}…' (shortened)"
        };
    }
}
