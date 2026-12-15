using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace ExamSphere.Api.Errors;

public static class ProblemDetailsServiceExtensions
{
    /// <summary>
    /// Writes an API error as RFC 7807 ProblemDetails: the status, its standard title and the detail. The framework
    /// adds the traceId, which the request log line also carries.
    /// </summary>
    public static ValueTask<bool> WriteErrorAsync(
        this IProblemDetailsService problemDetailsService,
        HttpContext httpContext,
        int status,
        string detail
    )
    {
        httpContext.Response.StatusCode = status;
        return problemDetailsService.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = new ProblemDetails
                {
                    Status = status,
                    Title = ReasonPhrases.GetReasonPhrase(status),
                    Detail = detail,
                },
            }
        );
    }
}
