using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace ExamSphere.Api.Errors;

/// <summary>
/// Centralized error handling: every exception becomes a ProblemDetails JSON response.
/// Expected errors keep their message; unexpected ones are logged and return a generic 500.
/// </summary>
public sealed partial class ApiExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ApiExceptionHandler> logger
) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        var (status, detail) = exception switch
        {
            ApiException api => (api.StatusCode, api.Message),
            // Raised by the server while reading a request body, e.g. 413 when it is above [RequestSizeLimit].
            BadHttpRequestException badRequest => (badRequest.StatusCode, badRequest.Message),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "This record was changed by another request. Refresh and try again."
            ),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => (
                StatusCodes.Status409Conflict,
                "A record with the same unique value already exists."
            ),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } => (
                StatusCodes.Status409Conflict,
                "This record is still used by other data, so the change was not allowed."
            ),
            // PostgreSQL text cannot hold U+0000, so any query or save with it fails with this code.
            PostgresException { SqlState: PostgresErrorCodes.CharacterNotInRepertoire }
            or DbUpdateException
            {
                InnerException: PostgresException { SqlState: PostgresErrorCodes.CharacterNotInRepertoire },
            } => (StatusCodes.Status400BadRequest, "Text cannot contain a null character."),
            _ => (StatusCodes.Status500InternalServerError, "Something went wrong on the server. Please try again."),
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
        }

        var extensions = (exception as ApiException)?.Extensions.ToDictionary();
        return await problemDetailsService.WriteErrorAsync(httpContext, status, detail, extensions);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled error on {Method} {Path}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string method, string path);
}
