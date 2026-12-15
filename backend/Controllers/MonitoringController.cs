using Invigilo.Api.Dtos;
using Invigilo.Api.Models;
using Invigilo.Api.Security;
using Invigilo.Api.Services;
using Invigilo.Api.Services.Csv;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Invigilo.Api.Controllers;

/// <summary>
/// Activity logs, live exam monitor, camera clips, identity photos, warnings and early ends, and dashboard for
/// admins (all exams) and examiners (own exams).
/// </summary>
[ApiController]
[Route("api")]
[Authorize(Roles = AppRoles.AdminOrExaminer)]
public sealed class MonitoringController(
    MonitoringService monitoringService,
    DashboardService dashboardService,
    CameraClipService cameraClipService,
    IdentityPhotoService identityPhotoService,
    ExaminerActionService examinerActionService
) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard(CancellationToken cancellationToken) =>
        dashboardService.GetAsync(User.GetCurrentUser(), cancellationToken);

    /// <summary>Activity log entries, newest first: the latest 1000, or any page of the whole log.</summary>
    [HttpGet("monitoring/logs")]
    public async Task<List<ActivityLogDto>> Logs(
        [FromQuery] int? examId,
        [FromQuery] int? studentId,
        [FromQuery] int? attemptId,
        [FromQuery] PageRequest paging,
        CancellationToken cancellationToken
    ) =>
        Response.WithTotalCount(
            await monitoringService.LogsAsync(
                User.GetCurrentUser(),
                examId,
                studentId,
                attemptId,
                paging,
                cancellationToken
            )
        );

    /// <summary>The latest 1000 entries of GET monitoring/logs (same filters) as a CSV file for spreadsheets.</summary>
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
            PageRequest.WholeList,
            cancellationToken
        );
        return File(CsvExports.ActivityLogs(logs.Items), CsvWriter.ContentType, "activity-logs.csv");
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

    /// <summary>
    /// Sends the student a warning. Their exam page shows it at once in a dialog they must acknowledge; it is
    /// also kept in the attempt's activity log. Only while the attempt is in progress.
    /// </summary>
    [HttpPost("monitoring/attempts/{attemptId:int}/warnings")]
    [EnableRateLimiting(RateLimitSetup.ExaminerActionsPolicy)]
    public async Task<IActionResult> WarnStudent(
        int attemptId,
        ExaminerWarningRequest request,
        CancellationToken cancellationToken
    )
    {
        await examinerActionService.WarnAsync(attemptId, User.GetCurrentUser(), request.Message!, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Ends the student's exam now: the answers saved so far are marked like a submit, the attempt becomes
    /// EndedByExaminer and the activity log keeps who ended it and why. The student's exam page closes at once.
    /// </summary>
    [HttpPost("monitoring/attempts/{attemptId:int}/end")]
    [EnableRateLimiting(RateLimitSetup.ExaminerActionsPolicy)]
    public async Task<IActionResult> EndAttempt(
        int attemptId,
        EndAttemptRequest request,
        CancellationToken cancellationToken
    )
    {
        await examinerActionService.EndAsync(attemptId, User.GetCurrentUser(), request.Reason!, cancellationToken);
        return NoContent();
    }
}
