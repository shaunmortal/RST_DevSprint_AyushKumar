using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Csv;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

/// <summary>
/// Activity logs, live exam monitor, camera clips, identity photos and dashboard for admins (all exams) and
/// examiners (own exams).
/// </summary>
[ApiController]
[Route("api")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class MonitoringController(
    MonitoringService monitoringService,
    DashboardService dashboardService,
    CameraClipService cameraClipService,
    IdentityPhotoService identityPhotoService
) : ControllerBase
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

    /// <summary>The webcam clips of one attempt in recording order, without the videos.</summary>
    [HttpGet("monitoring/attempts/{attemptId:int}/camera-clips")]
    public Task<List<CameraClipDto>> CameraClips(int attemptId, CancellationToken cancellationToken) =>
        cameraClipService.ListAsync(attemptId, User.GetCurrentUser(), cancellationToken);

    /// <summary>Plays one webcam clip: the video with the content type it was uploaded with.</summary>
    [HttpGet("monitoring/camera-clips/{clipId:long}")]
    public async Task<IActionResult> PlayCameraClip(long clipId, CancellationToken cancellationToken)
    {
        var (data, contentType) = await cameraClipService.GetVideoAsync(
            clipId,
            User.GetCurrentUser(),
            cancellationToken
        );
        return File(data, contentType);
    }

    /// <summary>The identity photos of one attempt (pose, size, capture time), without the images.</summary>
    [HttpGet("monitoring/attempts/{attemptId:int}/identity-photos")]
    public Task<List<IdentityPhotoDto>> IdentityPhotos(int attemptId, CancellationToken cancellationToken) =>
        identityPhotoService.ListAsync(attemptId, User.GetCurrentUser(), cancellationToken);

    /// <summary>One identity photo as image/jpeg. The pose is centre, left or right, in any case.</summary>
    [HttpGet("monitoring/attempts/{attemptId:int}/identity-photos/{pose:alpha}")]
    public async Task<IActionResult> IdentityPhoto(
        int attemptId,
        IdentityPose pose,
        CancellationToken cancellationToken
    )
    {
        var image = await identityPhotoService.GetImageAsync(
            attemptId,
            pose,
            User.GetCurrentUser(),
            cancellationToken
        );
        return File(image, IdentityPhotoRules.ContentType);
    }
}
