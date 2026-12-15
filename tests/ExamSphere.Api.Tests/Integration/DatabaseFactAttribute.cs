namespace ExamSphere.Api.Tests.Integration;

/// <summary>A test that needs PostgreSQL: skipped, not failed, when no test database is configured.</summary>
public sealed class DatabaseFactAttribute : FactAttribute
{
    public DatabaseFactAttribute()
    {
        if (ApiFactory.BaseConnectionString is null)
        {
            Skip = $"Set {ApiFactory.ConnectionStringVariable} to run the integration tests (see docs/HOW-TO-RUN.md).";
        }
    }
}
