// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Api.Authorization;
using Authora.Core.Application.Appearance.Get;
using Authora.Core.Application.Appearance.RemoveBackground;
using Authora.Core.Application.Appearance.RemoveLogo;
using Authora.Core.Application.Appearance.SetBackground;
using Authora.Core.Application.Appearance.SetLogo;
using Authora.Core.Application.Appearance.Update;
using Authora.Core.Application.Authorization;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Authora.Api.Controllers;

/// <summary>
///     Provides the Endpoints for the appearance of the sign-in and account pages: product name, colors and logo.
/// </summary>
/// <param name="getBrandingService">The Service to get the Branding.</param>
/// <param name="updateBrandingService">The Service to change the Branding.</param>
/// <param name="setBrandingLogoService">The Service to set the logo.</param>
/// <param name="removeBrandingLogoService">The Service to remove the logo.</param>
/// <param name="setBrandingBackgroundService">The Service to set the background image.</param>
/// <param name="removeBrandingBackgroundService">The Service to remove the background image.</param>
[ApiController]
[Authorize(AuthorizationPolicies.AdminApi)]
[Route("api/branding")]
[Tags("Branding")]
public sealed class BrandingController(
    GetBrandingService getBrandingService,
    UpdateBrandingService updateBrandingService,
    SetBrandingLogoService setBrandingLogoService,
    RemoveBrandingLogoService removeBrandingLogoService,
    SetBrandingBackgroundService setBrandingBackgroundService,
    RemoveBrandingBackgroundService removeBrandingBackgroundService) : ControllerBase
{
    /// <summary>
    ///     Gets the appearance of the sign-in and account pages.
    /// </summary>
    /// <remarks>
    ///     Until an administrator changes it, the defaults apply: "Authora", indigo, cool greys, rounded corners and
    ///     following the system's light or dark appearance.
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the Branding.</returns>
    /// <response code="200">Responds with the Branding.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType<GetBrandingResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Branding.Read)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        return Ok(await getBrandingService.ExecuteAsync(cancellationToken));
    }

    /// <summary>
    ///     Changes the product name, the colors, the corners, the color scheme, the layout and the footer links.
    /// </summary>
    /// <remarks>
    ///     White text on the accent color must reach a contrast of 4.5:1 (WCAG 2, AA). A lighter color is rejected,
    ///     and the message suggests a darker shade that works. The colors of the dark appearance are derived from it.
    ///     The pages of this instance show the change at once, other instances within 30 seconds.
    /// </remarks>
    /// <param name="request">The new appearance.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the Branding was changed.</response>
    /// <response code="400">Responds with validation problem details if a value is invalid, e.g. the accent color is too light.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Branding.Update)]
    public async Task<IActionResult> Update(UpdateBrandingRequest request, CancellationToken cancellationToken)
    {
        await updateBrandingService.ExecuteAsync(request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Sets the logo shown at the top of the sign-in and account pages and as the icon of the browser tab.
    /// </summary>
    /// <remarks>
    ///     The image is sent Base64-encoded: PNG, JPEG or WebP, at most 256 KiB. Its type is recognized from its
    ///     content. SVG is not accepted, because it can contain scripts. Authora serves the logo itself at
    ///     <c>/branding/logo</c>, so the pages load no images from other sites.
    /// </remarks>
    /// <param name="request">The image.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the logo was set.</response>
    /// <response code="400">Responds with validation problem details if the image is not valid Base64, too large or of another type.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("logo")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Branding.Update)]
    public async Task<IActionResult> SetLogo(SetBrandingLogoRequest request, CancellationToken cancellationToken)
    {
        await setBrandingLogoService.ExecuteAsync(request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Removes the logo, so the product name is shown alone.
    /// </summary>
    /// <remarks>
    ///     This operation is idempotent: removing a logo that is not set also succeeds.
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the logo was removed, or if none was set.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("logo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Branding.Update)]
    public async Task<IActionResult> RemoveLogo(CancellationToken cancellationToken)
    {
        await removeBrandingLogoService.ExecuteAsync(cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Sets the background image of the Card and Split layouts.
    /// </summary>
    /// <remarks>
    ///     The image is sent Base64-encoded: PNG, JPEG or WebP, at most 1 MiB. Its type is recognized from its content;
    ///     SVG is not accepted. Authora serves it at <c>/branding/background</c>. The Centered layout does not show it.
    /// </remarks>
    /// <param name="request">The image.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the background image was set.</response>
    /// <response code="400">Responds with validation problem details if the image is not valid Base64, too large or of another type.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("background")]
    [Consumes("application/json")]
    [RequestSizeLimit(2_000_000)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Branding.Update)]
    public async Task<IActionResult> SetBackground(SetBrandingBackgroundRequest request, CancellationToken cancellationToken)
    {
        await setBrandingBackgroundService.ExecuteAsync(request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Removes the background image.
    /// </summary>
    /// <remarks>
    ///     This operation is idempotent: removing a background image that is not set also succeeds. The Split layout
    ///     then shows the accent color instead.
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the background image was removed, or if none was set.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("background")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Branding.Update)]
    public async Task<IActionResult> RemoveBackground(CancellationToken cancellationToken)
    {
        await removeBrandingBackgroundService.ExecuteAsync(cancellationToken);

        return NoContent();
    }
}
