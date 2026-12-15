namespace ExamSphere.Api.Security;

/// <summary>
/// Response headers that stop a browser from sniffing, framing or leaking the API's responses. The strict
/// Content-Security-Policy is only for <c>/api</c>: JSON never needs scripts, styles or frames, but Swagger UI does.
/// </summary>
public static class SecurityHeaders
{
    private const string ReferrerPolicyHeader = "Referrer-Policy";
    private const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
    private static readonly PathString ApiPath = new("/api");

    /// <summary>Adds the headers just before each response starts, so error responses get them too.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(
            static (context, next) =>
            {
                context.Response.OnStarting(
                    static state =>
                    {
                        Apply((HttpContext)state);
                        return Task.CompletedTask;
                    },
                    context
                );
                return next(context);
            }
        );

    public static void Apply(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers[ReferrerPolicyHeader] = "no-referrer";
        if (context.Request.Path.StartsWithSegments(ApiPath))
        {
            headers.ContentSecurityPolicy = ApiContentSecurityPolicy;
        }
    }
}
