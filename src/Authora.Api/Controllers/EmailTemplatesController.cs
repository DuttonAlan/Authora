// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Api.Authorization;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.EmailTemplates;
using Authora.Core.Application.EmailTemplates.Get;
using Authora.Core.Application.EmailTemplates.GetAll;
using Authora.Core.Application.EmailTemplates.Reset;
using Authora.Core.Application.EmailTemplates.SendTest;
using Authora.Core.Application.EmailTemplates.Update;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Authora.Api.Controllers;

/// <summary>
///     Manages the texts of the emails Authora sends. The layout, the link and the code stay Authora's.
/// </summary>
/// <param name="getEmailTemplatesService">The Service to list the emails.</param>
/// <param name="getEmailTemplateService">The Service to get the texts of an email.</param>
/// <param name="updateEmailTemplateService">The Service to change the texts of an email.</param>
/// <param name="resetEmailTemplateService">The Service to reset the texts of an email.</param>
/// <param name="sendTestEmailService">The Service to send a test email.</param>
/// <response code="401">The Access Token is missing, invalid or expired.</response>
/// <response code="403">The Access Token lacks the Scope authora.admin, or the User lacks the Permission.</response>
[ApiController]
[Authorize(AuthorizationPolicies.AdminApi)]
[Route("api/email-templates")]
[Tags("Email templates")]
public sealed class EmailTemplatesController(
    GetEmailTemplatesService getEmailTemplatesService,
    GetEmailTemplateService getEmailTemplateService,
    UpdateEmailTemplateService updateEmailTemplateService,
    ResetEmailTemplateService resetEmailTemplateService,
    SendTestEmailService sendTestEmailService) : ControllerBase
{
    /// <summary>
    ///     List the emails Authora sends, and whether their texts were changed.
    /// </summary>
    /// <param name="language">The language whose changes <c>customized</c> and <c>modifiedAt</c> show, e.g. <c>de</c>. Default: the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The emails.</returns>
    /// <response code="200">Every email.</response>
    /// <response code="400">The language is not offered.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmailTemplateSummaryResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.EmailTemplates.Read)]
    public async Task<IActionResult> GetAll([FromQuery] string? language, CancellationToken cancellationToken)
    {
        return Ok(await getEmailTemplatesService.ExecuteAsync(language, cancellationToken));
    }

    /// <summary>
    ///     Get the texts of an email in a language, with the built-in ones and its placeholders.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="language">The language, e.g. <c>de</c>. Default: the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The texts.</returns>
    /// <response code="200">The texts that apply now.</response>
    /// <response code="400">The language is not offered.</response>
    /// <response code="404">There is no such email.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpGet("{type}")]
    [ProducesResponseType<EmailTemplateResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.EmailTemplates.Read)]
    public async Task<IActionResult> Get(string type, [FromQuery] string? language, CancellationToken cancellationToken)
    {
        return Ok(await getEmailTemplateService.ExecuteAsync(type, language, cancellationToken));
    }

    /// <summary>
    ///     Change the texts of an email in a language. All four texts are replaced; one that is null or empty keeps the built-in text.
    ///     It applies to the next email sent.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="request">The texts.</param>
    /// <param name="language">The language, e.g. <c>de</c>. Default: the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>The texts that apply now.</returns>
    /// <response code="200">The texts were saved.</response>
    /// <response code="400">A text has an unknown placeholder, is too long or has a line break where none is allowed, or a button text is given for an email without a button, or the language is not offered.</response>
    /// <response code="404">There is no such email.</response>
    /// <response code="409">Another administrator saved the texts of the same email at the same moment.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpPut("{type}")]
    [Consumes("application/json")]
    [ProducesResponseType<EmailTemplateResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.EmailTemplates.Update)]
    public async Task<IActionResult> Update(string type, UpdateEmailTemplateRequest request, [FromQuery] string? language, CancellationToken cancellationToken)
    {
        return Ok(await updateEmailTemplateService.ExecuteAsync(type, request, language, cancellationToken));
    }

    /// <summary>
    ///     Reset the texts of an email in a language to the built-in ones.
    /// </summary>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="language">The language, e.g. <c>de</c>. Default: the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>No content.</returns>
    /// <response code="204">The email uses the built-in texts, also if it did already.</response>
    /// <response code="400">The language is not offered.</response>
    /// <response code="404">There is no such email.</response>
    /// <response code="500">An unexpected error occurred.</response>
    [HttpDelete("{type}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [Authorize(PermissionNames.EmailTemplates.Update)]
    public async Task<IActionResult> Reset(string type, [FromQuery] string? language, CancellationToken cancellationToken)
    {
        await resetEmailTemplateService.ExecuteAsync(type, language, cancellationToken);

        return NoContent();
    }

    /// <summary>
    ///     Send a test of an email to the signed-in User, with sample values. The subject starts with <c>[Test]</c>;
    ///     the link opens the sign-in page, the code is <c>123456</c>.
    /// </summary>
    /// <remarks>
    ///     Without a body, the email has the texts a recipient with the language gets now: if those of the language
    ///     were not changed, the changed ones of the default language, if any. With a body, it has those texts, to try
    ///     them before saving; they are checked like for saving.
    /// </remarks>
    /// <param name="type">The email, e.g. <c>password-reset</c>.</param>
    /// <param name="request">Texts to try, or no body.</param>
    /// <param name="language">The language, e.g. <c>de</c>. Default: the default language.</param>
    /// <param name="cancellationToken">CancellationToken to cancel the request.</param>
    /// <returns>No content.</returns>
    /// <response code="204">The mail server accepted the email.</response>
    /// <response code="400">A text is not valid, as for saving, or the language is not offered.</response>
    /// <response code="404">There is no such email.</response>
    /// <response code="409">Email delivery is not configured, or the Access Token belongs to no User.</response>
    /// <response code="500">An unexpected error occurred.</response>
    /// <response code="502">The mail server could not be reached or rejected the email.</response>
    [HttpPost("{type}/test")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    [Authorize(PermissionNames.EmailTemplates.Update)]
    public async Task<IActionResult> SendTest(
        string type,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] UpdateEmailTemplateRequest? request,
        [FromQuery] string? language,
        CancellationToken cancellationToken)
    {
        await sendTestEmailService.ExecuteAsync(type, request, language, cancellationToken);

        return NoContent();
    }
}
