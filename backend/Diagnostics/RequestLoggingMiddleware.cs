using System.Diagnostics;
using System.Security.Claims;

using ExamSphere.Api.Security;

namespace ExamSphere.Api.Diagnostics;

/// <summary>
/// One structured log line per request: method, path, status code, elapsed time, user id and trace id. The trace id
/// is the <c>traceId</c> of every ProblemDetails error, so an error a user reports can be found in the log. Health
/// probes are skipped because a load balancer calls them every few seconds.
/// </summary>
public sealed partial class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    private const string AnonymousUser = "anonymous";
    private static readonly PathString HealthPath = new("/health");

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments(HealthPath))
        {
            await next(context);
            return;
        }

        var startedAt = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                LogRequest(
                    logger,
                    context.Request.Method,
                    context.Request.Path,
                    context.Response.StatusCode,
                    Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                    context.User.FindFirstValue(AppClaims.UserId) ?? AnonymousUser,
                    // The same value ASP.NET Core writes as ProblemDetails.traceId.
                    Activity.Current?.Id ?? context.TraceIdentifier
                );
            }
        }
    }

    [LoggerMessage(
        LogLevel.Information,
        "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0} ms (user {UserId}, trace {TraceId})",
        SkipEnabledCheck = true
    )]
    private static partial void LogRequest(
        ILogger logger,
        string method,
        PathString path,
        int statusCode,
        double elapsedMs,
        string userId,
        string traceId
    );
}
