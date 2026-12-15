namespace ExamSphere.Api.Dtos;

/// <summary>Body of /health/live and /health/ready: the overall status and each check, with durations in ms.</summary>
public sealed record HealthReportDto(string Status, double TotalDurationMs, IReadOnlyList<HealthCheckDto> Checks);

public sealed record HealthCheckDto(string Name, string Status, double DurationMs);
