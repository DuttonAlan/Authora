// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Api.Authorization;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Registration.Get;
using Authora.Core.Application.Registration.Update;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Authora.Api.Controllers;

/// <summary>
///     Manages whether people can create their own account (self-registration).
/// </summary>
/// <param name="getRegistrationPolicyService">The Service to get the policy.</param>
/// <param name="updateRegistrationPolicyService">The Service to change the policy.</param>
/// <response code="401">The Access Token is missing, invalid or expired.</response>
/// <response code="403">The Access Token lacks the Scope authora.admin, or the User lacks the Permission.</response>
[ApiController]
[Authorize(AuthorizationPolicies.AdminApi)]
[Route("api/registration-policy")]
[Tags("Registration")]
public sealed class RegistrationPolicyController(
    GetRegistrationPolicyService getRegistrationPolicyService,
    UpdateRegistrationPolicyService updateRegistrationPolicyService) : ControllerBase
{
    /// <summary>
    ///     Get whether people can create their own account.
    /// </summary>
    /// <remarks>
    ///     <c>emailEnabled</c> tells whether email delivery is configured: registration needs it, and is not offered
    ///     without it, even when enabled.
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The policy.</returns>
    /// <response code="200">The policy that applies now.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType<RegistrationPolicyResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Registration.Read)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        return Ok(await getRegistrationPolicyService.ExecuteAsync(cancellationToken));
    }

    /// <summary>
    ///     Change whether people can create their own account. Both settings are replaced. It applies at once; links
    ///     sent earlier stop working while registration is off.
    /// </summary>
    /// <param name="request">The new policy.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>No content.</returns>
    /// <response code="204">The policy was changed.</response>
    /// <response code="400">A setting is missing, or registration is to be turned on without email delivery.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Registration.Update)]
    public async Task<IActionResult> Update(UpdateRegistrationPolicyRequest request, CancellationToken cancellationToken)
    {
        await updateRegistrationPolicyService.ExecuteAsync(request, cancellationToken);

        return NoContent();
    }
}
