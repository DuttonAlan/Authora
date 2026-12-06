// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Api.Authorization;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.SigningKeys;
using Authora.Core.Application.SigningKeys.Get;
using Authora.Core.Application.SigningKeys.Revoke;
using Authora.Core.Application.SigningKeys.Rotate;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Authora.Api.Controllers;

/// <summary>
///     Provides the Endpoints to see the keys that sign ID Tokens, Logout Tokens and JWT Access Tokens, and to rotate
///     and revoke the keys Authora manages itself.
/// </summary>
/// <param name="getService">The Service to get the keys.</param>
/// <param name="rotateService">The Service to start a rotation.</param>
/// <param name="revokeService">The Service to revoke a key.</param>
[ApiController]
[Authorize(AuthorizationPolicies.AdminApi)]
[Route("api/signing-keys")]
[Tags("Signing keys")]
public sealed class SigningKeysController(
    GetSigningKeysService getService,
    RotateSigningKeyService rotateService,
    RevokeSigningKeyService revokeService) : ControllerBase
{
    /// <summary>
    ///     Gets the signing keys.
    /// </summary>
    /// <remarks>
    ///     With automatic key management, the keys Authora manages, newest first, including removed ones, then the key
    ///     files of <c>Authora:Oidc:AdditionalKeyPaths</c>. With key files, the files only. Private keys are never
    ///     returned.
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the keys.</returns>
    /// <response code="200">Responds with the mode of the key management and the keys.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType<SigningKeysResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.SigningKeys.Read)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await getService.ExecuteAsync(cancellationToken));
    }

    /// <summary>
    ///     Starts a rotation now.
    /// </summary>
    /// <remarks>
    ///     Creates a next key that is published in the JWKS at once and signs after <c>Authora:Oidc:AutomaticKeys:PublishLead</c>,
    ///     when the active key retires. Only with automatic key management.
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the new key.</returns>
    /// <response code="200">Responds with the new key.</response>
    /// <response code="409">Responds with problem details if the keys are key files, or a next key is already waiting.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("rotate")]
    [ProducesResponseType<SigningKeyResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.SigningKeys.Rotate)]
    public async Task<IActionResult> Rotate(CancellationToken cancellationToken)
    {
        return Ok(await rotateService.ExecuteAsync(cancellationToken));
    }

    /// <summary>
    ///     Revokes a key in an emergency, e.g. after its private key leaked.
    /// </summary>
    /// <remarks>
    ///     The key is removed from the JWKS at once and its private key deleted. If it was the active key, the next key
    ///     signs from now on, or a new key if there is none, without a lead time: tokens signed with the revoked key stop
    ///     validating, and Clients that cached the JWKS reject new tokens until they fetch it again. Other instances
    ///     switch within <c>Authora:Oidc:KeyReloadInterval</c>. Only with automatic key management.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of the key.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">The key was revoked.</response>
    /// <response code="404">Responds with problem details if no key with the given Id exists.</response>
    /// <response code="409">Responds with problem details if the keys are key files, or the key is no longer published.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.SigningKeys.Rotate)]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        await revokeService.ExecuteAsync(id, cancellationToken);

        return NoContent();
    }
}
