// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using System.ComponentModel.DataAnnotations;

using Authora.Api.Authorization;
using Authora.Api.RateLimiting;
using Authora.Core.Application.Audit.Activity;
using Authora.Core.Application.Audit.Export;
using Authora.Core.Application.Audit.Search;
using Authora.Core.Application.Audit.Verify;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.Paging;
using Authora.Core.Domain.Enums;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Authora.Api.Controllers;

/// <summary>
///     Provides the Endpoints to search the audit log, count its events and verify its hash chain.
/// </summary>
/// <param name="searchAuditEventsService">The Service to search the audit log.</param>
/// <param name="getAuditActivityService">The Service to count the events per hour.</param>
/// <param name="verifyAuditChainService">The Service to verify the hash chain of the audit log.</param>
/// <param name="auditExportService">The Service to export the audit log as NDJSON.</param>
[ApiController]
[Authorize(AuthorizationPolicies.AdminApi)]
[Route("api/audit-events")]
[Tags("Audit")]
public sealed class AuditEventsController(
    SearchAuditEventsService searchAuditEventsService,
    GetAuditActivityService getAuditActivityService,
    VerifyAuditChainService verifyAuditChainService,
    AuditExportService auditExportService) : ControllerBase
{
    /// <summary>
    ///     Searches the audit log, newest events first.
    /// </summary>
    /// <remarks>
    ///     All given criteria must match. Events are kept for <c>Authora:Cleanup:AuditRetention</c> and cannot be
    ///     changed or deleted through the API. Sign-in events have the User as their target, because nobody is signed
    ///     in yet when they occur.
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <param name="type" example="user">A Type (e.g. <c>user.created</c>) or an area (e.g. <c>user</c> for all <c>user.*</c> events).</param>
    /// <param name="actorUserId" example="3fa85f64-5717-4562-b3fc-2c963f66afa6">Only events caused by this User.</param>
    /// <param name="targetType" example="user">Only events about this kind of object: <c>user</c>, <c>role</c>, <c>group</c>, <c>scope</c>, <c>client</c> or <c>signing-key</c>.</param>
    /// <param name="targetId" example="3fa85f64-5717-4562-b3fc-2c963f66afa6">Only events about the object with this Id.</param>
    /// <param name="outcome" example="Failed">Only events with this outcome.</param>
    /// <param name="from" example="2026-10-01T00:00:00Z">Only events at or after this point in time.</param>
    /// <param name="to" example="2026-11-01T00:00:00Z">Only events before this point in time.</param>
    /// <param name="page" example="1">The 1-based number of the page.</param>
    /// <param name="pageSize" example="50">The number of events per page, at most 200.</param>
    /// <returns>200 OK with one page of events.</returns>
    /// <response code="200">Responds with the events on the requested page and the total number of matching events.</response>
    /// <response code="400">Responds with validation problem details if a query parameter is invalid, or <c>from</c> is not before <c>to</c>.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType<PagedResponse<AuditEventResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Audit.Read)]
    public async Task<IActionResult> Search(
        CancellationToken cancellationToken,
        [FromQuery, StringLength(100), RegularExpression("^[a-z0-9.-]+$")] string? type = null,
        [FromQuery] Guid? actorUserId = null,
        [FromQuery, StringLength(50), RegularExpression("^[a-z0-9-]+$")] string? targetType = null,
        [FromQuery, StringLength(200)] string? targetId = null,
        [FromQuery] AuditOutcome? outcome = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery, Range(1, 1_000_000)] int page = 1,
        [FromQuery, Range(1, 200)] int pageSize = 50)
    {
        var events = await searchAuditEventsService.ExecuteAsync(
            new AuditEventFilter(type, actorUserId, targetType, targetId, outcome, from, to),
            new PageRequest(page, pageSize),
            cancellationToken);

        return Ok(events);
    }

    /// <summary>
    ///     Counts the events of the audit log per hour, Type and outcome.
    /// </summary>
    /// <remarks>
    ///     For charts such as sign-ins per day: the hours are counted from <c>from</c>, rounded down to the full
    ///     minute, so a client that sends the local midnight gets its own hours, also at an offset such as +05:30, and
    ///     can add them up into its days. Hours without events are left out. The period may be at most 92 days long.
    /// </remarks>
    /// <param name="from" example="2026-11-21T00:00:00Z">The start of the period, inclusive.</param>
    /// <param name="to" example="2026-12-05T00:00:00Z">The end of the period, exclusive.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <param name="type" example="account">A Type (e.g. <c>account.sign-in</c>) or an area (e.g. <c>account</c> for all <c>account.*</c> events). All events if left out.</param>
    /// <returns>200 OK with the counts.</returns>
    /// <response code="200">Responds with the counts of the hours with events.</response>
    /// <response code="400">Responds with validation problem details if a query parameter is missing or invalid, <c>from</c> is not before <c>to</c>, or the period is longer than 92 days.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet("activity")]
    [ProducesResponseType<AuditActivityResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Audit.Read)]
    public async Task<IActionResult> Activity(
        [FromQuery, Required] DateTimeOffset? from,
        [FromQuery, Required] DateTimeOffset? to,
        CancellationToken cancellationToken,
        [FromQuery, StringLength(100), RegularExpression("^[a-z0-9.-]+$")] string? type = null)
    {
        var activity = await getAuditActivityService.ExecuteAsync(from!.Value, to!.Value, type, cancellationToken);

        return Ok(activity);
    }

    /// <summary>
    ///     Exports the sealed audit events of a range as NDJSON, for archiving and offline verification.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         One JSON object per line, in the order of the hash chain: the fields of each event as stored, with its
    ///         <c>sequence</c>, the hash of the previous link (<c>previousHash</c>) and its own <c>hash</c>. The hash covers
    ///         these fields, so every line can be checked on its own with the offline tool in <c>tools/audit-export-verify</c>.
    ///     </para>
    ///     <para>
    ///         The last line is the trailer, <c>{"export": {...}}</c>, with the range, the number of events written, the number
    ///         of events left out because they are not sealed yet (<c>unsealedEvents</c>), the first and last Sequence and the
    ///         chain head at the end of the export. An export without its trailer was cut off. The range may be at most 31 days
    ///         long. Each export is recorded as <c>audit.exported</c>.
    ///     </para>
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the export.</param>
    /// <param name="from" example="2026-11-01T00:00:00Z">The start of the range, inclusive.</param>
    /// <param name="to" example="2026-11-15T00:00:00Z">The end of the range, exclusive. At most 31 days after <c>from</c>.</param>
    /// <param name="type" example="user">A Type (e.g. <c>user.created</c>) or an area (e.g. <c>user</c>). All events if left out.</param>
    /// <returns>200 OK with the events as NDJSON.</returns>
    /// <response code="200">Responds with the NDJSON stream: one event per line, the trailer last.</response>
    /// <response code="400">Responds with validation problem details if a parameter is missing or invalid, <c>from</c> is not before <c>to</c>, or the range is longer than 31 days.</response>
    /// <response code="429">Responds with problem details if too many exports were requested from this IP address.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet("export")]
    [Produces("application/x-ndjson")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Audit.Export)]
    [EnableRateLimiting(RateLimitPolicies.AuditExport)]
    public async Task<IActionResult> Export(
        CancellationToken cancellationToken,
        [FromQuery, Required] DateTimeOffset? from,
        [FromQuery, Required] DateTimeOffset? to,
        [FromQuery, StringLength(100), RegularExpression("^[a-z0-9.-]+$")] string? type = null)
    {
        var request = new AuditExportRequest(from!.Value, to!.Value, type);

        // Checked before the headers are set, so an invalid range is answered as a validation error.
        AuditExportService.Validate(request);

        var fileName = $"authora-audit-{request.From.UtcDateTime:yyyyMMddHHmmss}-{request.To.UtcDateTime:yyyyMMddHHmmss}.ndjson";

        Response.ContentType = "application/x-ndjson";
        Response.Headers.ContentDisposition = $"attachment; filename=\"{fileName}\"";

        await auditExportService.ExecuteAsync(request, Response.Body, cancellationToken);

        return new EmptyResult();
    }

    /// <summary>
    ///     Verifies the hash chain of the audit log.
    /// </summary>
    /// <remarks>
    ///     New events are sealed into the chain every few seconds (<c>Authora:Audit:SealInterval</c>). The chain
    ///     detects sealed events that were changed or deleted in the database, and events that were inserted there
    ///     without being sealed. Someone with write access to the database could rebuild the whole chain, so compare
    ///     the result with a checkpoint (Sequence and hash) from the application logs, which the sealing writes after
    ///     every batch. Reads every event, so it can take a while.
    /// </remarks>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <param name="checkpointSequence" example="1532">The Sequence of a checkpoint from the application logs.</param>
    /// <param name="checkpointHash" example="9f2c…">The hash of the checkpoint. Required with <c>checkpointSequence</c>.</param>
    /// <returns>200 OK with the result, also if the chain is broken.</returns>
    /// <response code="200">Responds with the result. <c>isIntact</c> is false if the chain is broken, events are not sealed, or the checkpoint does not match.</response>
    /// <response code="400">Responds with validation problem details if only one part of the checkpoint is given or a part is malformed.</response>
    /// <response code="500">Responds with problem details if an unexpected error occurred.</response>
    [HttpGet("verification")]
    [ProducesResponseType<AuditChainVerificationResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.Audit.Verify)]
    public async Task<IActionResult> Verify(
        CancellationToken cancellationToken,
        [FromQuery, Range(1, long.MaxValue)] long? checkpointSequence = null,
        [FromQuery, RegularExpression("^[0-9a-fA-F]{64}$")] string? checkpointHash = null)
    {
        var result = await verifyAuditChainService.ExecuteAsync(checkpointSequence, checkpointHash, cancellationToken);

        return Ok(result);
    }
}
