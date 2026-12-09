// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Domain.Entities;

namespace Authora.Core.Application.Appearance.Get;

/// <summary>
///     The Service to get the Branding.
/// </summary>
/// <param name="brandingRepository">An Instance of a IBrandingRepository to get the Branding.</param>
public sealed class GetBrandingService(IBrandingRepository brandingRepository)
{
    /// <summary>
    ///     The path the logo is served at, see <see cref="GetBrandingResponse.LogoUrl"/>.
    /// </summary>
    public const string LogoPath = "/branding/logo";

    /// <summary>
    ///     The path the background image is served at, see <see cref="GetBrandingResponse.BackgroundUrl"/>.
    /// </summary>
    public const string BackgroundPath = "/branding/background";

    /// <summary>
    ///     Gets the Branding, or the defaults if it was never changed.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The Branding.</returns>
    public async Task<GetBrandingResponse> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var branding = await brandingRepository.GetBrandingAsNoTracking(cancellationToken) ?? Branding.CreateDefault();
        var snapshot = BrandingSnapshot.From(branding);

        return new GetBrandingResponse(
            branding.ProductName,
            branding.AccentColor,
            branding.NeutralTone,
            branding.CornerStyle,
            branding.ColorScheme,
            branding.Layout,
            branding.Design,
            branding.BackgroundPattern,
            branding.ShowSignInTarget,
            branding.PrivacyUrl,
            branding.TermsUrl,
            branding.SupportUrl,
            branding.LogoContentType,
            snapshot.HasLogo ? $"{LogoPath}?v={snapshot.Version}" : null,
            branding.BackgroundContentType,
            snapshot.HasBackground ? $"{BackgroundPath}?v={snapshot.Version}" : null,
            branding.ModifiedAt);
    }
}
