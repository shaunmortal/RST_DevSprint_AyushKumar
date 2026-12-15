using System.ComponentModel.DataAnnotations;

using ExamSphere.Api.AiProctoring;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ExamSphere.Api.Controllers;

/// <summary>Endpoints for the logged-in student: assigned exams, attempts, answers and own results.</summary>
[ApiController]
[Route("api/student")]
[Authorize(Roles = AppRoles.Student)]
public sealed class StudentController(
    AttemptService attemptService,
    ResultService resultService,
    MonitoringService monitoringService,
    CameraClipService cameraClipService,
    IdentityPhotoService identityPhotoService,
    AiSnapshotService aiSnapshotService
) : ControllerBase
{
    // The queue drains at the pace of the AI service; the next snapshot comes one interval later anyway.
    private const string QueueFullRetryAfterSeconds = "30";

    [HttpGet("exams")]
    public Task<List<StudentExamDto>> Exams(CancellationToken cancellationToken) =>
        attemptService.ListAsync(User.GetUserId(), cancellationToken);

    /// <summary>Starts the exam, or resumes the attempt already in progress (e.g. after a page refresh).</summary>
    [HttpPost("exams/{examId:int}/attempt")]
    public Task<AttemptDto> StartOrResume(int examId, CancellationToken cancellationToken) =>
        attemptService.StartOrResumeAsync(examId, User.GetUserId(), cancellationToken);

    /// <summary>
    /// Saves or changes answers and review marks. Send selectedOptionId = null to clear an answer, or leave it
    /// out to change only the mark.
    /// </summary>
    [HttpPut("attempts/{attemptId:int}/answers")]
    [EnableRateLimiting(RateLimitSetup.AnswerSavesPolicy)]
    public Task<SaveAnswersResponse> SaveAnswers(
        int attemptId,
        SaveAnswersRequest request,
        CancellationToken cancellationToken
    ) => attemptService.SaveAnswersAsync(attemptId, User.GetUserId(), request, cancellationToken);

    [HttpPost("attempts/{attemptId:int}/submit")]
    public Task<SubmitResponse> Submit(int attemptId, CancellationToken cancellationToken) =>
        attemptService.SubmitAsync(attemptId, User.GetUserId(), cancellationToken);

    /// <summary>
    /// Records a browser event (tab switch, focus loss, fullscreen exit, copy/paste...).
    /// Best-effort review signal only; it never changes marks.
    /// </summary>
    [HttpPost("attempts/{attemptId:int}/activity")]
    [EnableRateLimiting(RateLimitSetup.ActivityEventsPolicy)]
    public async Task<IActionResult> RecordActivity(
        int attemptId,
        ActivityRequest request,
        CancellationToken cancellationToken
    )
    {
        await monitoringService.RecordAsync(attemptId, User.GetUserId(), request, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Uploads one webcam clip. The body is the video itself (video/webm or video/mp4, at most 3 MB).
    /// Only for exams that require the camera; accepted during the attempt and up to 10 minutes after the
    /// submit, for clips that arrive late.
    /// </summary>
    [HttpPost("attempts/{attemptId:int}/camera-clips")]
    [RequestSizeLimit(CameraClipRules.MaxClipBytes)]
    [EnableRateLimiting(RateLimitSetup.CameraClipsPolicy)]
    public async Task<ActionResult<UploadCameraClipResponse>> UploadCameraClip(
        int attemptId,
        [FromQuery, Required] DateTimeOffset? startedAt,
        [FromQuery, Range(CameraClipRules.MinDurationMs, CameraClipRules.MaxDurationMs)] int durationMs,
        CancellationToken cancellationToken
    )
    {
        var clip = await cameraClipService.UploadAsync(
            attemptId,
            User.GetUserId(),
            startedAt!.Value,
            durationMs,
            Request.ContentType,
            Request.Body,
            cancellationToken
        );
        return StatusCode(StatusCodes.Status201Created, clip);
    }

    /// <summary>
    /// Uploads the three identity photos of the pre-exam check as multipart form fields centre, left and right:
    /// JPEG images of at most 150 KB each. Only for exams that require the camera, only while the attempt is in
    /// progress, and only once per attempt. Shares the camera clip rate limit.
    /// </summary>
    [HttpPost("attempts/{attemptId:int}/identity-photos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(IdentityPhotoRules.MaxRequestBytes)]
    [EnableRateLimiting(RateLimitSetup.CameraClipsPolicy)]
    public async Task<ActionResult<List<IdentityPhotoDto>>> UploadIdentityPhotos(
        int attemptId,
        [Required] IFormFile centre,
        [Required] IFormFile left,
        [Required] IFormFile right,
        CancellationToken cancellationToken
    )
    {
        var photos = await identityPhotoService.UploadAsync(
            attemptId,
            User.GetUserId(),
            [
                new(nameof(centre), IdentityPose.Centre, centre),
                new(nameof(left), IdentityPose.Left, left),
                new(nameof(right), IdentityPose.Right, right),
            ],
            cancellationToken
        );
        return StatusCode(StatusCodes.Status201Created, photos);
    }

    /// <summary>
    /// Queues one webcam snapshot for the optional AI review: a multipart form with a JPEG file field named
    /// "snapshot" (at most 150 KB). 202 when queued; 503 with Retry-After when the review queue is full.
    /// 404 when AI review is off. The snapshot is never stored.
    /// </summary>
    [HttpPost("attempts/{attemptId:int}/ai-snapshots")]
    [RequestSizeLimit(SnapshotRules.MaxRequestBytes)]
    [EnableRateLimiting(RateLimitSetup.AiSnapshotsPolicy)]
    public async Task<IActionResult> UploadAiSnapshot(
        int attemptId,
        IFormFile snapshot,
        CancellationToken cancellationToken
    )
    {
        if (await aiSnapshotService.QueueAsync(attemptId, User.GetUserId(), snapshot, cancellationToken))
        {
            return Accepted();
        }
        Response.Headers.RetryAfter = QueueFullRetryAfterSeconds;
        return Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            detail: "The AI review queue is full. This snapshot was skipped; send the next one later."
        );
    }

    /// <summary>The student's own results, for exams whose results are published.</summary>
    [HttpGet("results")]
    public Task<List<ResultDto>> Results(CancellationToken cancellationToken) =>
        resultService.ForStudentAsync(User.GetUserId(), cancellationToken);
}
