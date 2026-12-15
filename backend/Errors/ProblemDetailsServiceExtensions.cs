using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace ExamSphere.Api.Errors;

public static class ProblemDetailsServiceExtensions
{
    /// <summary>
    /// Writes an API error as RFC 7807 ProblemDetails: the status, its standard title, the detail and any extra members
    /// (such as an import's rowErrors). The framework adds the traceId, which the request log line also carries.
    /// </summary>
    public static ValueTask<bool> WriteErrorAsync(
        this IProblemDetailsService problemDetailsService,
        HttpContext httpContext,
        int status,
        string detail,
        IDictionary<string, object?>? extensions = null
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
                    Extensions = extensions ?? new Dictionary<string, object?>(),
                },
            }
        );
    }
}
