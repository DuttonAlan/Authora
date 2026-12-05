// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Api.Authorization;
using Authora.Core.Application.ApiRoles;
using Authora.Core.Application.ApiRoles.Create;
using Authora.Core.Application.ApiRoles.Delete;
using Authora.Core.Application.ApiRoles.GetAll;
using Authora.Core.Application.ApiRoles.Update;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Clients;
using Authora.Core.Application.Clients.AddRedirectUri;
using Authora.Core.Application.Clients.AddPostLogoutRedirectUri;
using Authora.Core.Application.Clients.AllowScope;
using Authora.Core.Application.Clients.CreateSecret;
using Authora.Core.Application.Clients.Delete;
using Authora.Core.Application.Clients.Disable;
using Authora.Core.Application.Clients.DisallowScope;
using Authora.Core.Application.Clients.Enable;
using Authora.Core.Application.Clients.Get;
using Authora.Core.Application.Clients.GetAll;
using Authora.Core.Application.Clients.Register;
using Authora.Core.Application.Clients.RemoveLogo;
using Authora.Core.Application.Clients.RemovePostLogoutRedirectUri;
using Authora.Core.Application.Clients.RemoveRedirectUri;
using Authora.Core.Application.Clients.RevokeSecret;
using Authora.Core.Application.Clients.SetFirstParty;
using Authora.Core.Application.Clients.SetLogo;
using Authora.Core.Application.Clients.SetMfaRequired;
using Authora.Core.Application.Clients.SetPkceOptional;
using Authora.Core.Application.Clients.SetPresentation;
using Authora.Core.Application.Clients.ServeScope;
using Authora.Core.Application.Clients.StopServingScope;
using Authora.Core.Application.Clients.Update;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Authora.Api.Controllers;

/// <summary>
///     Provides the Endpoints to do Client related operations.
/// </summary>
/// <param name="addPostLogoutRedirectUriService">The Service to register a Post-logout Redirect URI.</param>
/// <param name="addRedirectUriService">The Service to register a Redirect URI.</param>
/// <param name="allowScopeService">The Service to allow a Scope.</param>
/// <param name="createApiRoleService">The Service to create an API Role of the API.</param>
/// <param name="createClientSecretService">The Service to create a Secret.</param>
/// <param name="deleteApiRoleService">The Service to delete an API Role of the API.</param>
/// <param name="deleteClientService">The Service to delete the Client.</param>
/// <param name="disableClientService">The Service to disable the Client.</param>
/// <param name="disallowScopeService">The Service to disallow a Scope.</param>
/// <param name="enableClientService">The Service to enable the Client.</param>
/// <param name="getAllClientsService">The Service to get all Clients.</param>
/// <param name="getApiRolesService">The Service to get the API Roles of the API.</param>
/// <param name="getClientService">The Service to get the Client.</param>
/// <param name="registerClientService">The Service to register the Client.</param>
/// <param name="removePostLogoutRedirectUriService">The Service to remove a Post-logout Redirect URI.</param>
/// <param name="removeRedirectUriService">The Service to remove a Redirect URI.</param>
/// <param name="revokeClientSecretService">The Service to revoke a Secret.</param>
/// <param name="serveScopeService">The Service to serve a Scope as a resource server.</param>
/// <param name="setFirstPartyService">The Service to mark the Client as first-party or third-party.</param>
/// <param name="setMfaRequiredService">The Service to require multi-factor authentication for the Client or no longer require it.</param>
/// <param name="setPkceOptionalService">The Service to make PKCE optional for the Client or require it again.</param>
/// <param name="stopServingScopeService">The Service to stop serving a Scope.</param>
/// <param name="updateApiRoleService">The Service to update an API Role of the API.</param>
/// <param name="updateClientService">The Service to update the Client.</param>
/// <param name="setClientPresentationService">The Service to set the links of the application.</param>
/// <param name="setClientLogoService">The Service to set the logo of the application.</param>
/// <param name="removeClientLogoService">The Service to remove the logo of the application.</param>
[ApiController]
[Authorize(AuthorizationPolicies.AdminApi)]
[Route("api/clients")]
[Tags("Clients")]
public sealed class ClientsController(
    AddPostLogoutRedirectUriService addPostLogoutRedirectUriService,
    AddRedirectUriService addRedirectUriService,
    AllowScopeService allowScopeService,
    CreateApiRoleService createApiRoleService,
    CreateClientSecretService createClientSecretService,
    DeleteApiRoleService deleteApiRoleService,
    DeleteClientService deleteClientService,
    DisableClientService disableClientService,
    DisallowScopeService disallowScopeService,
    EnableClientService enableClientService,
    GetAllClientsService getAllClientsService,
    GetApiRolesService getApiRolesService,
    GetClientService getClientService,
    RegisterClientService registerClientService,
    RemovePostLogoutRedirectUriService removePostLogoutRedirectUriService,
    RemoveRedirectUriService removeRedirectUriService,
    RevokeClientSecretService revokeClientSecretService,
    ServeScopeService serveScopeService,
    SetFirstPartyService setFirstPartyService,
    SetMfaRequiredService setMfaRequiredService,
    SetPkceOptionalService setPkceOptionalService,
    StopServingScopeService stopServingScopeService,
    UpdateApiRoleService updateApiRoleService,
    UpdateClientService updateClientService,
    SetClientPresentationService setClientPresentationService,
    SetClientLogoService setClientLogoService,
    RemoveClientLogoService removeClientLogoService) : ControllerBase
{
    /// <summary>
    ///     Registers a Client.
    /// </summary>
    /// <remarks>
    ///     A Confidential Client gets its first Secret, which is returned in plain text only in this response.
    ///     Public Clients have no Secret. The Type cannot be changed later.
    /// </remarks>
    /// <param name="request">The request to register the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>201 Created with the Id of the Client and, for a Confidential Client, its first Secret.</returns>
    /// <response code="201">Responds with the Id of the registered Client, its first Secret if it is Confidential, and its location in the Location header.</response>
    /// <response code="400">Responds with validation problem details if the request body is invalid, e.g. an invalid Redirect URI, Grant Type, TTL or unknown Scope.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost]
    [Consumes("application/json")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<RegisterClientResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Create)]
    public async Task<IActionResult> Register(
        RegisterClientRequest request,
        CancellationToken cancellationToken)
    {
        var response = await registerClientService.ExecuteAsync(
            request,
            cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = response.Id }, response);
    }

    /// <summary>
    ///     Deletes the Client based on the given Id.
    /// </summary>
    /// <remarks>
    ///     The Client is removed together with its Secrets and Redirect URIs. To keep it, disable it instead.
    ///     This operation is idempotent: deleting a Client that does not exist also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the Client was deleted, or if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Delete)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        await deleteClientService.ExecuteAsync(id, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Gets all Clients, ordered by their Name.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with all Clients.</returns>
    /// <response code="200">Responds with all Clients, or an empty list if no Clients exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<GetAllClientsResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Read)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var clients = await getAllClientsService.ExecuteAsync(cancellationToken);

        return Ok(clients);
    }

    /// <summary>
    ///     Gets the Client based on the given Id.
    /// </summary>
    /// <remarks>
    ///     Includes the Redirect URIs, the allowed Scopes and the metadata of all Secrets. Secrets themselves are never returned.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the Client, or 404 Not Found if the Client does not exist.</returns>
    /// <response code="200">Responds with the Client matching the given Id.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<GetClientResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Read)]
    public async Task<IActionResult> Get(
        Guid id,
        CancellationToken cancellationToken)
    {
        var client = await getClientService.ExecuteAsync(id, cancellationToken);

        if (client is null)
        {
            return NotFound();
        }

        return Ok(client);
    }

    /// <summary>
    ///     Updates the Client based on the given Id.
    /// </summary>
    /// <remarks>
    ///     This is a partial update: only fields that are set in the request are changed,
    ///     fields that are null or missing are left unchanged. The Type cannot be changed.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="request">The request to update the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content if the Client was updated.</returns>
    /// <response code="204">Responds with no content once the Client was updated.</response>
    /// <response code="400">Responds with validation problem details if the request body is invalid, e.g. an invalid Grant Type, TTL or Resource Identifier, or JWT Access Tokens for a Client without Resource Identifier.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="409">Responds with problem details if <c>client_credentials</c> should be allowed for a first-party Client, another Client has the Resource Identifier, or DPoP should be required for the Client of the admin interface, which sends no proofs.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateClientRequest request,
        CancellationToken cancellationToken)
    {
        await updateClientService.ExecuteAsync(
            id,
            request,
            cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Enables the Client based on the given Id.
    /// </summary>
    /// <remarks>
    ///     An enabled Client can obtain tokens. Enabling a Client that is already enabled also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Client is enabled.</returns>
    /// <response code="204">Responds with no content once the Client was enabled.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/enable")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> Enable(
        Guid id,
        CancellationToken cancellationToken)
    {
        await enableClientService.ExecuteAsync(id, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Disables the Client based on the given Id.
    /// </summary>
    /// <remarks>
    ///     A disabled Client cannot obtain new tokens. Disabling a Client that is already disabled also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Client is disabled.</returns>
    /// <response code="204">Responds with no content once the Client was disabled.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/disable")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> Disable(
        Guid id,
        CancellationToken cancellationToken)
    {
        await disableClientService.ExecuteAsync(id, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Marks the Client as first-party, so Users are no longer asked for consent.
    /// </summary>
    /// <remarks>
    ///     Only for Clients of the same deployment as Authora, e.g. the admin interface: the Client obtains every
    ///     Scope it is allowed without asking the User, unless it sends <c>prompt=consent</c>. Marking a Client that
    ///     is already first-party also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Client is first-party.</returns>
    /// <response code="204">Responds with no content once the Client was marked as first-party.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}/first-party")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.ManageFirstParty)]
    public async Task<IActionResult> MarkFirstParty(
        Guid id,
        CancellationToken cancellationToken)
    {
        await setFirstPartyService.ExecuteAsync(id, isFirstParty: true, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Marks the Client as third-party again, so Users are asked for consent.
    /// </summary>
    /// <remarks>
    ///     Marking a Client that is already third-party also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Client is third-party.</returns>
    /// <response code="204">Responds with no content once the Client was marked as third-party.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/first-party")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.ManageFirstParty)]
    public async Task<IActionResult> MarkThirdParty(
        Guid id,
        CancellationToken cancellationToken)
    {
        await setFirstPartyService.ExecuteAsync(id, isFirstParty: false, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Lets a Confidential Client send authorization requests without PKCE.
    /// </summary>
    /// <remarks>
    ///     Only for OpenID Connect Clients that cannot send PKCE: they must protect their Authorization Codes with the
    ///     <c>nonce</c> instead (OAuth 2.1, Section 7.5.1). A request that does send PKCE is still checked, and a
    ///     code issued without PKCE is rejected if the token request contains a <c>code_verifier</c>. Public Clients
    ///     always need PKCE. Making PKCE optional for a Client for which it already is also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once PKCE is optional for the Client.</returns>
    /// <response code="204">Responds with no content once PKCE is optional for the Client.</response>
    /// <response code="400">Responds with problem details if the Client is a Public Client.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="409">Responds with problem details if the Client is first-party.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}/pkce-optional")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> MakePkceOptional(
        Guid id,
        CancellationToken cancellationToken)
    {
        await setPkceOptionalService.ExecuteAsync(id, isPkceOptional: true, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Requires PKCE again for every authorization request of the Client.
    /// </summary>
    /// <remarks>
    ///     Authorization Codes the Client obtained without PKCE before can no longer be exchanged. Requiring PKCE for
    ///     a Client that already requires it also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Client requires PKCE.</returns>
    /// <response code="204">Responds with no content once the Client requires PKCE.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/pkce-optional")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> RequirePkce(
        Guid id,
        CancellationToken cancellationToken)
    {
        await setPkceOptionalService.ExecuteAsync(id, isPkceOptional: false, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Requires multi-factor authentication for the Users of the Client.
    /// </summary>
    /// <remarks>
    ///     From now on, the Client only gets an Authorization Code for a Session with at least two factors (<c>acr</c>
    ///     <c>urn:authora:acr:mfa</c> or stronger): a User whose Session has the password only completes their second
    ///     factor first, and a User without one sets up an authenticator app. With <c>prompt=none</c>, such requests
    ///     are answered with <c>interaction_required</c>. Codes issued before without a second factor can no longer be
    ///     exchanged; existing Grants stay valid. Requiring it for a Client that already requires it also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Client requires multi-factor authentication.</returns>
    /// <response code="204">Responds with no content once the Client requires multi-factor authentication.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}/mfa-required")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> RequireMfa(
        Guid id,
        CancellationToken cancellationToken)
    {
        await setMfaRequiredService.ExecuteAsync(id, requiresMfa: true, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     No longer requires multi-factor authentication for the Users of the Client.
    /// </summary>
    /// <remarks>
    ///     The Client still gets the <c>amr</c> and <c>acr</c> of every sign-in in its ID Tokens and can ask for a
    ///     second factor with <c>acr_values</c>. Succeeds also if the Client did not require it.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Client no longer requires multi-factor authentication.</returns>
    /// <response code="204">Responds with no content once the Client no longer requires multi-factor authentication.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/mfa-required")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> AllowWithoutMfa(
        Guid id,
        CancellationToken cancellationToken)
    {
        await setMfaRequiredService.ExecuteAsync(id, requiresMfa: false, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Registers a Redirect URI for the Client.
    /// </summary>
    /// <remarks>
    ///     This operation is idempotent: registering a Redirect URI that is already registered also succeeds.
    ///     A first-party Client gets no new Redirect URIs, because it gets codes without asking the User: mark it as
    ///     third-party first.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="request">The request with the Redirect URI.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Redirect URI is registered.</returns>
    /// <response code="204">Responds with no content once the Redirect URI was registered.</response>
    /// <response code="400">Responds with problem details if the Redirect URI is not absolute, contains a fragment or does not use HTTPS.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="409">Responds with problem details if the Client is first-party, or requires DPoP and the Redirect URI is that of the admin interface.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/redirect-uris")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> AddRedirectUri(
        Guid id,
        AddRedirectUriRequest request,
        CancellationToken cancellationToken)
    {
        await addRedirectUriService.ExecuteAsync(id, request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Removes a Redirect URI from the Client.
    /// </summary>
    /// <remarks>
    ///     The URI is passed in the query string and compared exactly (case-sensitive).
    ///     This operation is idempotent: removing a Redirect URI that is not registered also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="uri" example="https://shop.example.com/callback">The Redirect URI to remove.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Redirect URI is removed.</returns>
    /// <response code="204">Responds with no content once the Redirect URI was removed, or if it was not registered.</response>
    /// <response code="400">Responds with validation problem details if the uri query parameter is missing.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/redirect-uris")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> RemoveRedirectUri(
        Guid id,
        [FromQuery, Required, StringLength(2048, MinimumLength = 1)] string uri,
        CancellationToken cancellationToken)
    {
        await removeRedirectUriService.ExecuteAsync(id, uri, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Registers a Post-logout Redirect URI for the Client.
    /// </summary>
    /// <remarks>
    ///     After signing a User out at the request of the Client (RP-initiated logout), Authora sends the browser to
    ///     the <c>post_logout_redirect_uri</c> only if it exactly matches a registered one. This operation is
    ///     idempotent: registering a URI that is already registered also succeeds. Like Redirect URIs, none can be
    ///     added while the Client is first-party, so the logout of the admin interface cannot become an open redirect.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="request">The request with the Post-logout Redirect URI.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Post-logout Redirect URI is registered.</returns>
    /// <response code="204">Responds with no content once the Post-logout Redirect URI was registered.</response>
    /// <response code="400">Responds with problem details if the URI is not absolute, contains a fragment or does not use HTTPS.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="409">Responds with problem details if the Client is first-party.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/post-logout-redirect-uris")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> AddPostLogoutRedirectUri(
        Guid id,
        AddPostLogoutRedirectUriRequest request,
        CancellationToken cancellationToken)
    {
        await addPostLogoutRedirectUriService.ExecuteAsync(id, request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Removes a Post-logout Redirect URI from the Client.
    /// </summary>
    /// <remarks>
    ///     The URI is passed in the query string and compared exactly (case-sensitive).
    ///     This operation is idempotent: removing a URI that is not registered also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="uri" example="https://shop.example.com/signed-out">The Post-logout Redirect URI to remove.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Post-logout Redirect URI is removed.</returns>
    /// <response code="204">Responds with no content once the Post-logout Redirect URI was removed, or if it was not registered.</response>
    /// <response code="400">Responds with validation problem details if the uri query parameter is missing.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/post-logout-redirect-uris")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> RemovePostLogoutRedirectUri(
        Guid id,
        [FromQuery, Required, StringLength(2048, MinimumLength = 1)] string uri,
        CancellationToken cancellationToken)
    {
        await removePostLogoutRedirectUriService.ExecuteAsync(id, uri, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Allows the Client to request a Scope.
    /// </summary>
    /// <remarks>
    ///     This operation is idempotent: allowing a Scope that is already allowed also succeeds.
    ///     A first-party Client is allowed no new Scopes, because it obtains them without asking the User: mark it as
    ///     third-party first.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="scopeId" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of the Scope.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Scope is allowed.</returns>
    /// <response code="204">Responds with no content once the Scope was allowed.</response>
    /// <response code="404">Responds with problem details if no Client or no Scope with the given Id exists.</response>
    /// <response code="409">Responds with problem details if the Client is first-party.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}/scopes/{scopeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> AllowScope(
        Guid id,
        Guid scopeId,
        CancellationToken cancellationToken)
    {
        await allowScopeService.ExecuteAsync(id, scopeId, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Disallows the Client to request a Scope.
    /// </summary>
    /// <remarks>
    ///     This operation is idempotent: disallowing a Scope that is not allowed also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="scopeId" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of the Scope.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Scope is disallowed.</returns>
    /// <response code="204">Responds with no content once the Scope was disallowed, or if it was not allowed.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/scopes/{scopeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> DisallowScope(
        Guid id,
        Guid scopeId,
        CancellationToken cancellationToken)
    {
        await disallowScopeService.ExecuteAsync(id, scopeId, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Makes the Client serve a Scope as a resource server.
    /// </summary>
    /// <remarks>
    ///     The Client can then introspect Access Tokens of other Clients that contain this Scope, and sees only the
    ///     Scopes it serves. Only Confidential Clients can serve Scopes, and never System Scopes such as
    ///     <c>openid</c> or <c>authora.admin</c>, which only Authora serves.
    ///     This operation is idempotent: serving a Scope that is already served also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="scopeId" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of the Scope.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Scope is served.</returns>
    /// <response code="204">Responds with no content once the Scope is served.</response>
    /// <response code="404">Responds with problem details if no Client or no Scope with the given Id exists.</response>
    /// <response code="409">Responds with problem details if the Client is a Public Client, which cannot introspect tokens, or the Scope is a System Scope, which only Authora serves.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}/served-scopes/{scopeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> ServeScope(
        Guid id,
        Guid scopeId,
        CancellationToken cancellationToken)
    {
        await serveScopeService.ExecuteAsync(id, scopeId, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Stops the Client from serving a Scope as a resource server.
    /// </summary>
    /// <remarks>
    ///     This operation is idempotent: stopping a Scope that is not served also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="scopeId" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of the Scope.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Scope is no longer served.</returns>
    /// <response code="204">Responds with no content once the Scope is no longer served, or if it was not served.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/served-scopes/{scopeId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> StopServingScope(
        Guid id,
        Guid scopeId,
        CancellationToken cancellationToken)
    {
        await stopServingScopeService.ExecuteAsync(id, scopeId, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Gets the API Roles of the Client, ordered by their Name.
    /// </summary>
    /// <remarks>
    ///     API Roles are the Roles an API defines for its own authorization. They are released as <c>roles</c> only in
    ///     Access Tokens meant for this API, never Authora's admin Roles or Permissions.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the API Roles of the Client.</returns>
    /// <response code="200">Responds with the API Roles of the Client, or an empty list if it has none.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet("{id:guid}/api-roles")]
    [ProducesResponseType<IReadOnlyList<ApiRoleResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Read)]
    public async Task<IActionResult> GetApiRoles(
        Guid id,
        CancellationToken cancellationToken)
    {
        var apiRoles = await getApiRolesService.ExecuteAsync(id, cancellationToken);

        return Ok(apiRoles);
    }

    /// <summary>
    ///     Creates an API Role of the Client, which must be an API (have a Resource Identifier).
    /// </summary>
    /// <remarks>
    ///     The Name is released in the <c>roles</c> claim and cannot be changed later. Leading and trailing whitespace
    ///     is trimmed from the Display Name and the Description. Assign the API Role to Users and Groups with
    ///     <c>PUT /api/users/{id}/api-roles/{apiRoleId}</c> and <c>PUT /api/groups/{id}/api-roles/{apiRoleId}</c>.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="request">The request to create the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>201 Created with the API Role.</returns>
    /// <response code="201">Responds with the created API Role.</response>
    /// <response code="400">Responds with validation problem details if the request body is invalid.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="409">Responds with problem details if the Client has no Resource Identifier, or the Name is already used by another API Role of the Client.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/api-roles")]
    [Consumes("application/json")]
    [ProducesResponseType<ApiRoleResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> CreateApiRole(
        Guid id,
        CreateApiRoleRequest request,
        CancellationToken cancellationToken)
    {
        var apiRole = await createApiRoleService.ExecuteAsync(id, request, cancellationToken);

        return CreatedAtAction(nameof(GetApiRoles), new { id }, apiRole);
    }

    /// <summary>
    ///     Updates an API Role of the Client.
    /// </summary>
    /// <remarks>
    ///     This is a partial update: only fields that are set in the request are changed. An empty Description
    ///     removes it. The Name cannot be changed, because the API checks it.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="apiRoleId" example="0199d1a2-7c3e-7b4a-9f10-5d2e8c1a4b77">Id of the API Role.</param>
    /// <param name="request">The request to update the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the API Role is updated.</returns>
    /// <response code="204">Responds with no content once the API Role was updated.</response>
    /// <response code="400">Responds with validation problem details if the request body is invalid.</response>
    /// <response code="404">Responds with problem details if the Client has no API Role with the given Id.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}/api-roles/{apiRoleId:guid}")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> UpdateApiRole(
        Guid id,
        Guid apiRoleId,
        UpdateApiRoleRequest request,
        CancellationToken cancellationToken)
    {
        await updateApiRoleService.ExecuteAsync(id, apiRoleId, request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Deletes an API Role of the Client.
    /// </summary>
    /// <remarks>
    ///     Its assignments to Users and Groups are deleted with it. Opaque Access Tokens lose it at their next
    ///     introspection; JWT Access Tokens keep it until they expire.
    ///     This operation is idempotent: deleting an API Role that does not exist also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="apiRoleId" example="0199d1a2-7c3e-7b4a-9f10-5d2e8c1a4b77">Id of the API Role.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the API Role was deleted, or if the Client has no API Role with the given Id.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/api-roles/{apiRoleId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> DeleteApiRole(
        Guid id,
        Guid apiRoleId,
        CancellationToken cancellationToken)
    {
        await deleteApiRoleService.ExecuteAsync(id, apiRoleId, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Creates a new Secret for the Client.
    /// </summary>
    /// <remarks>
    ///     Only Confidential Clients have Secrets. Existing Secrets stay active, so a Secret can be rotated
    ///     without downtime: create a new Secret, update the Client application, then revoke the old Secret.
    ///     The plain-text Secret is returned only in this response. The request body is optional.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="request">The optional request with the expiry of the Secret.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>201 Created with the new Secret.</returns>
    /// <response code="201">Responds with the new Secret, including its plain-text value.</response>
    /// <response code="400">Responds with problem details if the expiry is not in the future or more than 730 days from now.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="409">Responds with problem details if the Client is a Public Client, which cannot have Secrets.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/secrets")]
    [Consumes("application/json")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<IssuedClientSecretResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.ManageSecrets)]
    public async Task<IActionResult> CreateSecret(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateClientSecretRequest? request,
        CancellationToken cancellationToken)
    {
        var secret = await createClientSecretService.ExecuteAsync(
            id,
            request ?? new CreateClientSecretRequest(ExpiresAt: null),
            cancellationToken);

        return CreatedAtAction(nameof(Get), new { id }, secret);
    }

    /// <summary>
    ///     Revokes a Secret of the Client.
    /// </summary>
    /// <remarks>
    ///     A revoked Secret can no longer be used, but is kept for history.
    ///     This operation is idempotent: revoking an already revoked Secret also succeeds and keeps the original revocation time.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-5c963f66afa6">Id of the Client.</param>
    /// <param name="secretId" example="0199d1a2-7c3e-7b4a-9f10-6c963f66afa6">Id of the Secret.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content once the Secret is revoked.</returns>
    /// <response code="204">Responds with no content once the Secret was revoked.</response>
    /// <response code="404">Responds with problem details if no Client or no Secret with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/secrets/{secretId:guid}/revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.ManageSecrets)]
    public async Task<IActionResult> RevokeSecret(
        Guid id,
        Guid secretId,
        CancellationToken cancellationToken)
    {
        await revokeClientSecretService.ExecuteAsync(id, secretId, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Sets the homepage, privacy policy and terms of service of the application.
    /// </summary>
    /// <remarks>
    ///     The sign-in and consent pages show them next to the name of the Client. All three are replaced; null or an
    ///     empty string removes a link. Each must be an absolute HTTPS link.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of the Client.</param>
    /// <param name="request">The links.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the links were set.</response>
    /// <response code="400">Responds with validation problem details if a link is not an absolute HTTPS link or too long.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}/presentation")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> SetPresentation(Guid id, SetClientPresentationRequest request, CancellationToken cancellationToken)
    {
        await setClientPresentationService.ExecuteAsync(id, request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Sets the logo of the application.
    /// </summary>
    /// <remarks>
    ///     The sign-in and consent pages show it next to the name of the Client. The image is sent Base64-encoded:
    ///     PNG, JPEG or WebP, at most 256 KiB, recognized from its content; SVG is not accepted. Authora serves it at
    ///     <c>/clients/{id}/logo</c>, so the pages load no images from other sites.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of the Client.</param>
    /// <param name="request">The image.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the logo was set.</response>
    /// <response code="400">Responds with validation problem details if the image is not valid Base64, too large or of another type.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}/logo")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> SetLogo(Guid id, SetClientLogoRequest request, CancellationToken cancellationToken)
    {
        await setClientLogoService.ExecuteAsync(id, request, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Removes the logo of the application.
    /// </summary>
    /// <remarks>
    ///     This operation is idempotent: removing a logo that is not set also succeeds.
    /// </remarks>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4c963f66afa6">Id of the Client.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">Responds with no content once the logo was removed, or if none was set.</response>
    /// <response code="404">Responds with problem details if no Client with the given Id exists.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}/logo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Clients.Update)]
    public async Task<IActionResult> RemoveLogo(Guid id, CancellationToken cancellationToken)
    {
        await removeClientLogoService.ExecuteAsync(id, cancellationToken);

        return NoContent();
    }
}
