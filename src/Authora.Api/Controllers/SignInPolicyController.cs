// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Api.Authorization;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.SignInPolicies.Get;
using Authora.Core.Application.SignInPolicies.Preview;
using Authora.Core.Application.SignInPolicies.Update;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Authora.Api.Controllers;

/// <summary>
///     Manages how Users sign in.
/// </summary>
/// <param name="getSignInPolicyService">The Service to get the policy.</param>
/// <param name="updateSignInPolicyService">The Service to change the policy.</param>
/// <param name="previewSignInPolicyService">The Service to see the effect of a change.</param>
/// <response code="401">The Access Token is missing, invalid or expired.</response>
/// <response code="403">The Access Token lacks the Scope authora.admin, or the User lacks the Permission.</response>
[ApiController]
[Authorize(AuthorizationPolicies.AdminApi)]
[Route("api/sign-in-policy")]
[Tags("Sign-in policy")]
public sealed class SignInPolicyController(
    GetSignInPolicyService getSignInPolicyService,
    UpdateSignInPolicyService updateSignInPolicyService,
    PreviewSignInPolicyService previewSignInPolicyService) : ControllerBase
{
    /// <summary>
    ///     Get how Users sign in.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The policy.</returns>
    /// <response code="200">The policy that applies now.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType<SignInPolicyResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.SignInPolicy.Read)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        return Ok(await getSignInPolicyService.ExecuteAsync(cancellationToken));
    }

    /// <summary>
    ///     Change how Users sign in. All settings are replaced. It applies from the next sign-in on; Sessions stay.
    /// </summary>
    /// <param name="request">The new policy.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>No content.</returns>
    /// <response code="204">The policy was changed.</response>
    /// <response code="400">A setting is missing, or the settings cannot work, e.g. no way to sign in is left.</response>
    /// <response code="409">The caller could not sign in anymore.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.SignInPolicy.Update)]
    public async Task<IActionResult> Update(UpdateSignInPolicyRequest request, CancellationToken cancellationToken)
    {
        await updateSignInPolicyService.ExecuteAsync(request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     See how many Users could not sign in with other settings, without saving them.
    /// </summary>
    /// <param name="request">The settings to check.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The effect.</returns>
    /// <response code="200">The effect of the settings.</response>
    /// <response code="400">A setting is missing, or the settings contradict each other.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPost("preview")]
    [Consumes("application/json")]
    [ProducesResponseType<PreviewSignInPolicyResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.SignInPolicy.Read)]
    public async Task<IActionResult> Preview(UpdateSignInPolicyRequest request, CancellationToken cancellationToken)
    {
        return Ok(await previewSignInPolicyService.ExecuteAsync(request, cancellationToken));
    }
}
