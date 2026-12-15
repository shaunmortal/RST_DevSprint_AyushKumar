using ExamSphere.Api.Dtos;

using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ExamSphere.Api.Diagnostics;

/// <summary>
/// Probes for a load balancer or container platform. <c>GET /health/live</c> checks nothing but the process, so a
/// database outage never gets the API restarted; <c>GET /health/ready</c> also checks the database, so traffic only
/// goes to an instance that can serve it. Both are anonymous, never rate limited, and the body holds only statuses
/// and durations: no exception messages or connection details. Unhealthy returns 503.
/// </summary>
public static class HealthEndpoints
{
    private const string ReadyTag = "ready";

    // A probe needs a quick answer; a hung connection attempt would otherwise hold it for Npgsql's 15 s timeout.
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(3);

    public static IServiceCollection AddExamSphereHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: [ReadyTag], timeout: CheckTimeout);
        return services;
    }

    public static IEndpointRouteBuilder MapExamSphereHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        var health = endpoints.MapGroup("/health").AllowAnonymous().DisableRateLimiting();
        health.MapHealthChecks(
            "/live",
            new HealthCheckOptions { Predicate = static _ => false, ResponseWriter = WriteReportAsync }
        );
        health.MapHealthChecks(
            "/ready",
            new HealthCheckOptions
            {
                Predicate = static check => check.Tags.Contains(ReadyTag),
                ResponseWriter = WriteReportAsync,
            }
        );
        return endpoints;
    }

    private static Task WriteReportAsync(HttpContext context, HealthReport report) =>
        context.Response.WriteAsJsonAsync(
            new HealthReportDto(
                report.Status.ToString(),
                report.TotalDuration.TotalMilliseconds,
                [
                    .. report.Entries.Select(entry => new HealthCheckDto(
                        entry.Key,
                        entry.Value.Status.ToString(),
                        entry.Value.Duration.TotalMilliseconds
                    )),
                ]
            ),
            context.RequestAborted
        );
}
