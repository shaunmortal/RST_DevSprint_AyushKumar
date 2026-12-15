using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>
/// The three identity photos (centre, left, right) taken in the pre-exam check of an exam that requires the
/// camera. A student uploads them once for their own attempt; the examiner of the exam and admins view them
/// next to the camera clips. Evidence for review only: they never change marks.
/// </summary>
public sealed class IdentityPhotoService(
    AppDbContext db,
    AttemptFinalizer finalizer,
    MonitorNotifier notifier,
    TimeProvider clock
)
{
    public async Task<List<IdentityPhotoDto>> UploadAsync(
        int attemptId,
        int studentId,
        IReadOnlyList<IdentityPhotoUpload> uploads,
        CancellationToken cancellationToken
    )
    {
        if (!IdentityPhotoRules.IsCompleteSet(uploads.Select(upload => upload.Pose)))
        {
            throw ApiException.BadRequest("Send one identity photo for each pose: centre, left and right.");
        }
        // The files are checked before the attempt is locked, so a bad request holds no lock.
        var images = new List<(IdentityPose Pose, byte[] Data)>(uploads.Count);
        foreach (var upload in uploads)
        {
            images.Add((upload.Pose, await ReadPhotoAsync(upload, cancellationToken)));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var attempt = await LockAttemptAcceptingPhotosAsync(attemptId, studentId, now, cancellationToken);

        var photos = images.ConvertAll(image => new IdentityPhoto
        {
            AttemptId = attemptId,
            Pose = image.Pose,
            ContentType = IdentityPhotoRules.ContentType,
            SizeBytes = image.Data.Length,
            CapturedAtUtc = now,
            Data = image.Data,
        });
        db.IdentityPhotos.AddRange(photos);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        // The live monitor shows the photo count, like the clip count.
        notifier.AttemptUpdated(attempt.ExaminationId, attemptId);
        return [.. photos.OrderBy(p => p.Pose).Select(p => new IdentityPhotoDto(p.Pose, p.SizeBytes, p.CapturedAtUtc))];
    }

    /// <summary>The photos of one attempt in the order centre, left, right. The images are not loaded here.</summary>
    public async Task<List<IdentityPhotoDto>> ListAsync(
        int attemptId,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        if (!await db.IsAttemptVisibleAsync(attemptId, user, cancellationToken))
        {
            throw ApiException.NotFound($"Attempt {attemptId} was not found.");
        }

        var photos = await db
            .IdentityPhotos.AsNoTracking()
            .Where(p => p.AttemptId == attemptId)
            .Select(p => new IdentityPhotoDto(p.Pose, p.SizeBytes, p.CapturedAtUtc))
            .ToListAsync(cancellationToken);
        // Sorted here: the database stores the pose as text, which would sort by name.
        return [.. photos.OrderBy(p => p.Pose)];
    }

    /// <summary>One photo's JPEG image.</summary>
    public async Task<byte[]> GetImageAsync(
        int attemptId,
        IdentityPose pose,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        var visibleExamIds = db.Examinations.VisibleTo(user).Select(e => e.Id);
        return await db
                .IdentityPhotos.AsNoTracking()
                .Where(p =>
                    p.AttemptId == attemptId && p.Pose == pose && visibleExamIds.Contains(p.Attempt.ExaminationId)
                )
                .Select(p => p.Data)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw ApiException.NotFound($"The {pose} identity photo of attempt {attemptId} was not found.");
    }

    /// <summary>
    /// Locks the student's own attempt, like every other change to an attempt, so two uploads at the same time
    /// cannot both pass the "only once" check. Call inside a transaction.
    /// </summary>
    private async Task<ExamAttempt> LockAttemptAcceptingPhotosAsync(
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
        var requiresCamera = await db
            .Examinations.Where(e => e.Id == attempt.ExaminationId)
            .Select(e => e.RequireCamera)
            .FirstAsync(cancellationToken);
        if (!requiresCamera)
        {
            throw ApiException.Conflict("This exam does not use the camera, so identity photos are not taken.");
        }
        // After the deadline the attempt is closed even if the auto-submit tick has not run yet.
        if (attempt.Status != AttemptStatus.InProgress || nowUtc >= attempt.DeadlineUtc)
        {
            throw ApiException.Conflict("Identity photos can only be taken while the exam is in progress.");
        }
        if (await db.IdentityPhotos.AnyAsync(p => p.AttemptId == attemptId, cancellationToken))
        {
            throw ApiException.Conflict("Identity photos were already taken for this attempt.");
        }
        return attempt;
    }

    /// <summary>
    /// Reads one photo after checking its size. The form reader has already buffered the file, so its length is
    /// known; the bytes themselves must start like a JPEG, whatever the file name or content type claim.
    /// </summary>
    private static async Task<byte[]> ReadPhotoAsync(IdentityPhotoUpload upload, CancellationToken cancellationToken)
    {
        if (upload.File.Length == 0)
        {
            throw ApiException.BadRequest($"The {upload.FieldName} photo is empty.");
        }
        if (!IdentityPhotoRules.IsAllowedSize(upload.File.Length))
        {
            throw new ApiException(
                StatusCodes.Status413PayloadTooLarge,
                $"The {upload.FieldName} photo is larger than {IdentityPhotoRules.MaxPhotoBytes} bytes."
            );
        }

        var data = new byte[upload.File.Length];
        await using var stream = upload.File.OpenReadStream();
        await stream.ReadExactlyAsync(data, cancellationToken);
        if (!IdentityPhotoRules.IsJpeg(data))
        {
            throw new ApiException(
                StatusCodes.Status415UnsupportedMediaType,
                "Send each identity photo as a JPEG image."
            );
        }
        return data;
    }
}

/// <summary>One uploaded photo and the form field it came in, e.g. ("centre", Centre, file).</summary>
public sealed record IdentityPhotoUpload(string FieldName, IdentityPose Pose, IFormFile File);
