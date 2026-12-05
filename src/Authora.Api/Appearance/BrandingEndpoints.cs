// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Abstractions;
using Authora.Core.Application.Appearance;
using Authora.Core.Application.Appearance.Get;
using Authora.Core.Application.Clients;

using Microsoft.Net.Http.Headers;

namespace Authora.Api.Appearance;

/// <summary>
///     The public addresses of the Branding (its stylesheet, logo and background image) and of the logos of Clients, which every page may load.
/// </summary>
public static class BrandingEndpoints
{
    /// <summary>
    ///     The path of the stylesheet, see <see cref="BrandingStylesheet"/>.
    /// </summary>
    public const string StylesheetPath = "/branding.css";

    /// <summary>
    ///     The query parameter with the version of the Branding, see <see cref="BrandingSnapshot.Version"/>.
    /// </summary>
    public const string VersionParameter = "v";

    /// <summary>
    ///     Maps the stylesheet and the logo.
    /// </summary>
    /// <param name="endpoints">The endpoints of the application.</param>
    public static void MapBranding(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(StylesheetPath, ServeStylesheetAsync).ExcludeFromDescription();
        endpoints.MapGet(GetBrandingService.LogoPath, ServeLogoAsync).ExcludeFromDescription();
        endpoints.MapGet(GetBrandingService.BackgroundPath, ServeBackgroundAsync).ExcludeFromDescription();
        endpoints.MapGet(ClientLogoPath.Template, ServeClientLogoAsync).ExcludeFromDescription();
    }

    /// <summary>
    ///     The address of the stylesheet with the current version, so browsers load a changed Branding at once.
    /// </summary>
    /// <param name="branding">The Branding.</param>
    /// <returns>The path with the version.</returns>
    public static string GetStylesheetUrl(BrandingSnapshot branding)
    {
        ArgumentNullException.ThrowIfNull(branding);

        return $"{StylesheetPath}?{VersionParameter}={branding.Version}";
    }

    /// <summary>
    ///     The address of the background image with the current version, or null without one.
    /// </summary>
    /// <param name="branding">The Branding.</param>
    /// <returns>The path with the version, or null.</returns>
    public static string? GetBackgroundUrl(BrandingSnapshot branding)
    {
        ArgumentNullException.ThrowIfNull(branding);

        return branding.HasBackground ? $"{GetBrandingService.BackgroundPath}?{VersionParameter}={branding.Version}" : null;
    }

    /// <summary>
    ///     The address of the logo with the current version, or null without a logo.
    /// </summary>
    /// <param name="branding">The Branding.</param>
    /// <returns>The path with the version, or null.</returns>
    public static string? GetLogoUrl(BrandingSnapshot branding)
    {
        ArgumentNullException.ThrowIfNull(branding);

        return branding.HasLogo ? $"{GetBrandingService.LogoPath}?{VersionParameter}={branding.Version}" : null;
    }

    private static async Task<IResult> ServeStylesheetAsync(HttpContext context, BrandingCache cache, CancellationToken cancellationToken)
    {
        var branding = await cache.GetAsync(cancellationToken);

        if (IsNotModified(context, branding.Version))
        {
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        return Results.Text(BrandingStylesheet.Render(branding), "text/css; charset=utf-8");
    }

    private static async Task<IResult> ServeLogoAsync(HttpContext context, BrandingCache cache, CancellationToken cancellationToken)
    {
        var branding = await cache.GetAsync(cancellationToken);

        if (branding.Logo is not { } logo)
        {
            return Results.NotFound();
        }

        if (IsNotModified(context, branding.Version))
        {
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        return Results.Bytes(logo, branding.LogoContentType);
    }

    private static async Task<IResult> ServeBackgroundAsync(HttpContext context, BrandingCache cache, CancellationToken cancellationToken)
    {
        var branding = await cache.GetAsync(cancellationToken);

        if (branding.Background is not { } background)
        {
            return Results.NotFound();
        }

        if (IsNotModified(context, branding.Version))
        {
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        return Results.Bytes(background, branding.BackgroundContentType);
    }

    private static async Task<IResult> ServeClientLogoAsync(Guid id, HttpContext context, IClientLogoRepository repository, CancellationToken cancellationToken)
    {
        var logo = await repository.GetLogoAsNoTracking(id, cancellationToken);

        if (logo is null)
        {
            return Results.NotFound();
        }

        if (IsNotModified(context, logo.Version))
        {
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        return Results.Bytes(logo.Image, logo.ContentType);
    }

    /// <summary>
    ///     Sets the caching headers: an address with the current version never changes, so it is cached for a year;
    ///     any other is checked with its ETag on every use.
    /// </summary>
    private static bool IsNotModified(HttpContext context, string version)
    {
        var etag = new EntityTagHeaderValue($"\"{version}\"");
        var headers = context.Response.GetTypedHeaders();

        headers.ETag = etag;
        headers.CacheControl = context.Request.Query[VersionParameter] == version
            ? new CacheControlHeaderValue { Public = true, MaxAge = TimeSpan.FromDays(365), Extensions = { new NameValueHeaderValue("immutable") } }
            : new CacheControlHeaderValue { NoCache = true };

        return context.Request.GetTypedHeaders().IfNoneMatch.Any(value => value.Compare(etag, useStrongComparison: false));
    }
}
