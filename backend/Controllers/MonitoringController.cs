using ExamSphere.Api.Dtos;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Csv;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

/// <summary>Activity logs, live exam monitor and dashboard for admins (all exams) and examiners (own exams).</summary>
[ApiController]
[Route("api")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class MonitoringController(MonitoringService monitoringService, DashboardService dashboardService)
    : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard(CancellationToken cancellationToken) =>
        dashboardService.GetAsync(User.GetCurrentUser(), cancellationToken);

    [HttpGet("monitoring/logs")]
    public Task<List<ActivityLogDto>> Logs(
        [FromQuery] int? examId,
        [FromQuery] int? studentId,
        [FromQuery] int? attemptId,
        CancellationToken cancellationToken
    ) => monitoringService.LogsAsync(User.GetCurrentUser(), examId, studentId, attemptId, cancellationToken);

    /// <summary>The entries of GET monitoring/logs (same filters, same limit) as a CSV file for spreadsheets.</summary>
    [HttpGet("monitoring/logs/export")]
    public async Task<FileContentResult> ExportLogs(
        [FromQuery] int? examId,
        [FromQuery] int? studentId,
        [FromQuery] int? attemptId,
        CancellationToken cancellationToken
    )
    {
        var logs = await monitoringService.LogsAsync(
            User.GetCurrentUser(),
            examId,
            studentId,
            attemptId,
            cancellationToken
        );
        return File(CsvExports.ActivityLogs(logs), CsvWriter.ContentType, "activity-logs.csv");
    }

    [HttpGet("monitoring/exams/{examId:int}")]
    public Task<List<StudentMonitorDto>> ExamMonitor(int examId, CancellationToken cancellationToken) =>
        monitoringService.ExamMonitorAsync(examId, User.GetCurrentUser(), cancellationToken);
}
