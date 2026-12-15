using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>
/// Webcam clips for exams that require the camera. Students upload clips of their own attempt;
/// examiners list and play the clips of their own exams, admins of every exam. Like the activity
/// log, the video is evidence for the examiner to review and never changes marks.
/// </summary>
public sealed class CameraClipService(
    AppDbContext db,
    AttemptFinalizer finalizer,
    MonitorNotifier notifier,
    TimeProvider clock
)
{
    private const int ReadBufferBytes = 81_920;

    public async Task<UploadCameraClipResponse> UploadAsync(
        int attemptId,
        int studentId,
        DateTimeOffset startedAt,
        int durationMs,
        string? contentType,
        Stream body,
        CancellationToken cancellationToken
    )
    {
        if (!CameraClipRules.IsAllowedContentType(contentType))
        {
            throw new ApiException(
                StatusCodes.Status415UnsupportedMediaType,
                "Send the camera clip as video/webm or video/mp4."
            );
        }
        var data = await ReadClipAsync(body, cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var attempt = await LockAttemptAcceptingClipsAsync(attemptId, studentId, now, cancellationToken);
        await EnsureWithinAttemptLimitsAsync(attempt, data.Length, cancellationToken);

        var (fromUtc, toUtc) = CameraClipRules.RecordedSpan(
            startedAt.UtcDateTime,
            durationMs,
            attempt.StartedAtUtc,
            attempt.SubmittedAtUtc ?? attempt.DeadlineUtc,
            now
        );
        var clip = new CameraClip
        {
            AttemptId = attemptId,
            RecordedFromUtc = fromUtc,
            RecordedToUtc = toUtc,
            ReceivedAtUtc = now,
            ContentType = contentType,
            SizeBytes = data.Length,
            Data = data,
        };
        db.CameraClips.Add(clip);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        notifier.AttemptUpdated(attempt.ExaminationId, attemptId);
        return new UploadCameraClipResponse(clip.Id, fromUtc, toUtc, clip.SizeBytes);
    }

    /// <summary>The clips of one attempt in recording order. The videos are not loaded here.</summary>
    public async Task<List<CameraClipDto>> ListAsync(
        int attemptId,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        var visibleExamIds = db.Examinations.VisibleTo(user).Select(e => e.Id);
        var isVisible = await db.ExamAttempts.AnyAsync(
            a => a.Id == attemptId && visibleExamIds.Contains(a.ExaminationId),
            cancellationToken
        );
        if (!isVisible)
        {
            throw ApiException.NotFound($"Attempt {attemptId} was not found.");
        }

        return await db
            .CameraClips.AsNoTracking()
            .Where(c => c.AttemptId == attemptId)
            .OrderBy(c => c.RecordedFromUtc)
            .ThenBy(c => c.Id)
            .Select(c => new CameraClipDto(c.Id, c.RecordedFromUtc, c.RecordedToUtc, c.SizeBytes, c.ContentType))
            .ToListAsync(cancellationToken);
    }

    /// <summary>One clip's video and the content type it was uploaded with, for playback.</summary>
    public async Task<(byte[] Data, string ContentType)> GetVideoAsync(
        long clipId,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        var visibleExamIds = db.Examinations.VisibleTo(user).Select(e => e.Id);
        var clip =
            await db
                .CameraClips.AsNoTracking()
                .Where(c => c.Id == clipId && visibleExamIds.Contains(c.Attempt.ExaminationId))
                .Select(c => new { c.Data, c.ContentType })
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw ApiException.NotFound($"Camera clip {clipId} was not found.");
        return (clip.Data, clip.ContentType);
    }

    /// <summary>
    /// Locks the student's own attempt, like every other change to an attempt, so parallel uploads cannot
    /// pass the limits together. Call inside a transaction.
    /// </summary>
    private async Task<ExamAttempt> LockAttemptAcceptingClipsAsync(
        int attemptId,
        int studentId,
        DateTime nowUtc,
        CancellationToken cancellationToken
    )
    {
        var attempt = await finalizer.LockAsync(attemptId, cancellationToken);
        // Another student's attempt is reported as "not found" so its existence is not revealed.
        if (attempt is null || attempt.StudentId != studentId)
        {
            throw ApiException.NotFound($"Attempt {attemptId} was not found.");
        }
        // RequireCamera cannot change once the exam has attempts (editing the exam is refused then), so no lock.
        var requiresCamera = await db
            .Examinations.Where(e => e.Id == attempt.ExaminationId)
            .Select(e => e.RequireCamera)
            .FirstAsync(cancellationToken);
        if (!requiresCamera)
        {
            throw ApiException.Conflict("This exam does not record the camera, so camera clips are not accepted.");
        }
        if (!CameraClipRules.AcceptsClips(attempt.Status, attempt.SubmittedAtUtc, nowUtc))
        {
            throw ApiException.Conflict("This attempt has ended, so camera clips can no longer be uploaded.");
        }
        return attempt;
    }

    /// <summary>
    /// A full attempt gets 422, not 409: 409 tells the browser that the attempt has closed, and this one may
    /// still be running.
    /// </summary>
    private async Task EnsureWithinAttemptLimitsAsync(
        ExamAttempt attempt,
        int newClipBytes,
        CancellationToken cancellationToken
    )
    {
        var saved = db.CameraClips.Where(c => c.AttemptId == attempt.Id);
        var savedCount = await saved.CountAsync(cancellationToken);
        var savedBytes = await saved.SumAsync(c => (long)c.SizeBytes, cancellationToken);
        var plannedLength = attempt.DeadlineUtc - attempt.StartedAtUtc;
        if (!CameraClipRules.IsWithinAttemptLimits(plannedLength, savedCount, savedBytes, newClipBytes))
        {
            throw new ApiException(
                StatusCodes.Status422UnprocessableEntity,
                "The recording limit for this attempt was reached."
            );
        }
    }

    /// <summary>
    /// Reads the clip, refusing it as soon as it passes the size limit. Kestrel also applies
    /// [RequestSizeLimit], but this count does not depend on the server or on the Content-Length header.
    /// </summary>
    private static async Task<byte[]> ReadClipAsync(Stream body, CancellationToken cancellationToken)
    {
        using var clip = new MemoryStream();
        var buffer = new byte[ReadBufferBytes];
        int read;
        while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (clip.Length + read > CameraClipRules.MaxClipBytes)
            {
                throw new ApiException(
                    StatusCodes.Status413PayloadTooLarge,
                    $"A camera clip can be at most {CameraClipRules.MaxClipBytes} bytes."
                );
            }
            clip.Write(buffer, 0, read);
        }
        return clip.Length > 0 ? clip.ToArray() : throw ApiException.BadRequest("The camera clip is empty.");
    }
}
