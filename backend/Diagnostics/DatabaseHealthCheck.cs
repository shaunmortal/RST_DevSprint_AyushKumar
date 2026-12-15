using ExamSphere.Api.Data;

using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ExamSphere.Api.Diagnostics;

/// <summary>Healthy while PostgreSQL accepts connections: without the database the API cannot serve any request.</summary>
public sealed class DatabaseHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    ) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus);
}
