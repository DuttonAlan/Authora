// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Api.Authorization;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Paging;
using Authora.Core.Application.Webhooks;
using Authora.Core.Application.Webhooks.Create;
using Authora.Core.Application.Webhooks.Delete;
using Authora.Core.Application.Webhooks.Deliveries;
using Authora.Core.Application.Webhooks.Get;
using Authora.Core.Application.Webhooks.List;
using Authora.Core.Application.Webhooks.RotateSecret;
using Authora.Core.Application.Webhooks.SetEnabled;
using Authora.Core.Application.Webhooks.Test;
using Authora.Core.Application.Webhooks.Update;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Authora.Api.Controllers;

/// <summary>
///     Provides the Endpoints to manage the webhooks that receive audit events.
/// </summary>
/// <param name="listWebhooksService">The Service to list the webhooks.</param>
/// <param name="getWebhookService">The Service to get a webhook.</param>
/// <param name="createWebhookService">The Service to create a webhook.</param>
/// <param name="updateWebhookService">The Service to change a webhook.</param>
/// <param name="setWebhookEnabledService">The Service to enable or disable a webhook.</param>
/// <param name="rotateWebhookSecretService">The Service to rotate the secret of a webhook.</param>
/// <param name="testWebhookService">The Service to send a test event.</param>
/// <param name="getWebhookDeliveriesService">The Service to get the delivery history.</param>
/// <param name="deleteWebhookService">The Service to delete a webhook.</param>
[ApiController]
[Authorize(AuthorizationPolicies.AdminApi)]
[Route("api/webhooks")]
[Tags("Webhooks")]
public sealed class WebhooksController(
    ListWebhooksService listWebhooksService,
    GetWebhookService getWebhookService,
    CreateWebhookService createWebhookService,
    UpdateWebhookService updateWebhookService,
    SetWebhookEnabledService setWebhookEnabledService,
    RotateWebhookSecretService rotateWebhookSecretService,
    TestWebhookService testWebhookService,
    GetWebhookDeliveriesService getWebhookDeliveriesService,
    DeleteWebhookService deleteWebhookService) : ControllerBase
{
    /// <summary>
    ///     Lists the webhooks, by Name. Their secrets are never returned.
    /// </summary>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the webhooks.</returns>
    /// <response code="200">Responds with the webhooks.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<WebhookResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Read)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        return Ok(await listWebhooksService.ExecuteAsync(cancellationToken));
    }

    /// <summary>
    ///     Gets a webhook. Its secret is never returned.
    /// </summary>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the webhook.</returns>
    /// <response code="200">Responds with the webhook.</response>
    /// <response code="404">Responds with problem details if the webhook does not exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet("{id:guid}", Name = nameof(Get))]
    [ProducesResponseType<WebhookResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Read)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await getWebhookService.ExecuteAsync(id, cancellationToken));
    }

    /// <summary>
    ///     Creates an enabled webhook. The secret is returned once, here: Authora signs every message with it, and the
    ///     receiver verifies the signature with it (see the how-to <em>Stream audit events</em>).
    /// </summary>
    /// <remarks>
    ///     <c>eventTypes</c> filters the events: Types such as <c>user.created</c> or areas such as <c>user.*</c>; empty or
    ///     left out for all events. <c>outcome</c> is <c>Succeeded</c>, <c>Failed</c>, or left out for both. The URL must
    ///     use HTTPS. A webhook sends every event that matches to the URL, including e-mail addresses and IP addresses.
    /// </remarks>
    /// <param name="request">The settings of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>201 Created with the Id of the webhook and its secret.</returns>
    /// <response code="201">Responds with the Id of the webhook and its secret, which is shown only now.</response>
    /// <response code="400">Responds with validation problem details if a value is invalid, e.g. the URL is not HTTPS.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost]
    [ProducesResponseType<CreatedWebhookResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Manage)]
    public async Task<IActionResult> Create([FromBody] CreateWebhookRequest request, CancellationToken cancellationToken)
    {
        var created = await createWebhookService.ExecuteAsync(request, cancellationToken);

        return CreatedAtRoute(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>
    ///     Changes the Name, URL and filters of a webhook. Replaces them all. The secret and the state are not changed.
    /// </summary>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
    /// <param name="request">The new settings.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the changed webhook.</returns>
    /// <response code="200">Responds with the changed webhook.</response>
    /// <response code="400">Responds with validation problem details if a value is invalid.</response>
    /// <response code="404">Responds with problem details if the webhook does not exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<WebhookResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Manage)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateWebhookRequest request, CancellationToken cancellationToken)
    {
        return Ok(await updateWebhookService.ExecuteAsync(id, request, cancellationToken));
    }

    /// <summary>
    ///     Enables a webhook. Events that occurred while it was disabled are not delivered.
    /// </summary>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the webhook.</returns>
    /// <response code="200">Responds with the webhook.</response>
    /// <response code="404">Responds with problem details if the webhook does not exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/enable")]
    [ProducesResponseType<WebhookResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Manage)]
    public async Task<IActionResult> Enable(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await setWebhookEnabledService.ExecuteAsync(id, enabled: true, cancellationToken));
    }

    /// <summary>
    ///     Disables a webhook. Its due deliveries are given up, not sent.
    /// </summary>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the webhook.</returns>
    /// <response code="200">Responds with the webhook.</response>
    /// <response code="404">Responds with problem details if the webhook does not exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/disable")]
    [ProducesResponseType<WebhookResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Manage)]
    public async Task<IActionResult> Disable(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await setWebhookEnabledService.ExecuteAsync(id, enabled: false, cancellationToken));
    }

    /// <summary>
    ///     Replaces the secret of a webhook. The previous secret stays valid for 24 hours, so the receiver can switch
    ///     without losing events: messages are signed with both until then.
    /// </summary>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the new secret.</returns>
    /// <response code="200">Responds with the new secret, which is shown only now.</response>
    /// <response code="404">Responds with problem details if the webhook does not exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/rotate-secret")]
    [ProducesResponseType<WebhookSecretResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Manage)]
    public async Task<IActionResult> RotateSecret(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await rotateWebhookSecretService.ExecuteAsync(id, cancellationToken));
    }

    /// <summary>
    ///     Sends a <c>webhook.test</c> event to the URL right away and reports the status code of the response. Changes
    ///     nothing: no delivery is created and the webhook keeps its state.
    /// </summary>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>200 OK with the result of the test.</returns>
    /// <response code="200">Responds with whether the receiver accepted the test event, with the status code or the error.</response>
    /// <response code="404">Responds with problem details if the webhook does not exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpPost("{id:guid}/test")]
    [ProducesResponseType<WebhookTestResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Manage)]
    public async Task<IActionResult> Test(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await testWebhookService.ExecuteAsync(id, cancellationToken));
    }

    /// <summary>
    ///     Gets the delivery history of a webhook, newest first. Delivered and given up deliveries are kept for the retention.
    /// </summary>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <param name="page" example="1">The 1-based number of the page.</param>
    /// <param name="pageSize" example="50">The number of deliveries per page, at most 200.</param>
    /// <returns>200 OK with one page of deliveries.</returns>
    /// <response code="200">Responds with the deliveries on the requested page and their total.</response>
    /// <response code="400">Responds with validation problem details if a query parameter is invalid.</response>
    /// <response code="404">Responds with problem details if the webhook does not exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet("{id:guid}/deliveries")]
    [ProducesResponseType<PagedResponse<WebhookDeliveryResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Read)]
    public async Task<IActionResult> Deliveries(
        Guid id,
        CancellationToken cancellationToken,
        [FromQuery, Range(1, 1_000_000)] int page = 1,
        [FromQuery, Range(1, 200)] int pageSize = 50)
    {
        return Ok(await getWebhookDeliveriesService.ExecuteAsync(id, new PageRequest(page, pageSize), cancellationToken));
    }

    /// <summary>
    ///     Deletes a webhook with its deliveries, including the pending ones.
    /// </summary>
    /// <param name="id" example="0199d1a2-7c3e-7b4a-9f10-4b1e2a7c9d01">Id of the webhook.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>204 No Content.</returns>
    /// <response code="204">The webhook was deleted.</response>
    /// <response code="404">Responds with problem details if the webhook does not exist.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Webhooks.Manage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await deleteWebhookService.ExecuteAsync(id, cancellationToken);

        return NoContent();
    }
}
