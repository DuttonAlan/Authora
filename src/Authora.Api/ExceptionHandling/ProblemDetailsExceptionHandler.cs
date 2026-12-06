// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Email;
using Authora.Core.Application.Exceptions;
using Authora.Core.Domain.Exceptions;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Authora.Api.ExceptionHandling;

/// <summary>
///     Maps expected exceptions to problem details responses with a matching status code.
///     All other exceptions are left to the default handler, which returns 500.
/// </summary>
/// <param name="problemDetailsService">The Service to write the problem details response.</param>
public sealed class ProblemDetailsExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, detail) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, exception.Message),

            // The caller has the Permission for the action, but not the rights it would give out or act on.
            ForbiddenException => (StatusCodes.Status403Forbidden, exception.Message),

            // InvalidOperationException is deliberately not mapped: framework code (e.g. EF Core) throws it for bugs,
            // which must stay a 500 without exposing the message. Services throw ConflictException for rule violations.
            ConflictException => (StatusCodes.Status409Conflict, exception.Message),

            // A unique index was violated, e.g. by a concurrent request that passed the same uniqueness check.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }
                => (StatusCodes.Status409Conflict, "The resource conflicts with an existing resource."),

            // A concurrency token did not match, because a concurrent request changed the same resource.
            DbUpdateConcurrencyException
                => (StatusCodes.Status409Conflict, "The resource was changed by another request. Load it again and retry."),

            // ArgumentException is deliberately not mapped for the same reason as InvalidOperationException.
            // Domain and services throw DomainValidationException for invalid input.
            DomainValidationException => (StatusCodes.Status400BadRequest, exception.Message),

            // PostgreSQL cannot store or compare text with U+0000, wherever the request contains it.
            PostgresException { SqlState: PostgresErrorCodes.CharacterNotInRepertoire }
                or DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.CharacterNotInRepertoire } }
                => (StatusCodes.Status400BadRequest, "The request contains a character that is not allowed, e.g. U+0000."),

            // Without the message: it names the SMTP server and can quote its reply. The server log has the reason.
            EmailDeliveryException
                => (StatusCodes.Status502BadGateway, "The email could not be sent. The server log has the reason."),
            _ => (0, null)
        };

        if (statusCode == 0)
        {
            return false;
        }

        httpContext.Response.StatusCode = statusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = statusCode,
                Detail = detail
            }
        });
    }
}
