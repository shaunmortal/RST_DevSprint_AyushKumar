using ExamSphere.Api.Dtos;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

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

    [HttpGet("monitoring/exams/{examId:int}")]
    public Task<List<StudentMonitorDto>> ExamMonitor(int examId, CancellationToken cancellationToken) =>
        monitoringService.ExamMonitorAsync(examId, User.GetCurrentUser(), cancellationToken);
}
