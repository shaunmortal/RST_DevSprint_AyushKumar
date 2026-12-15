using System.Threading.Channels;

using ExamSphere.Api.Data;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.AiProctoring;

/// <summary>A webcam snapshot waiting in memory for AI review. It is never stored.</summary>
public sealed record SnapshotJob(int AttemptId, int ExamId, ReadOnlyMemory<byte> Image, DateTime ReceivedAtUtc);

/// <summary>
/// Accepts webcam snapshots for the optional AI review. A snapshot is checked, put on the in-memory queue for
/// <see cref="AiSnapshotWorker"/> and never stored, so the request does not wait for the AI service.
/// </summary>
public sealed class AiSnapshotService(
    AppDbContext db,
    AiProctoringOptions options,
    Channel<SnapshotJob> queue,
    TimeProvider clock
)
{
    /// <summary>
    /// Queues the snapshot. False when the queue is full: the AI service is behind, and this snapshot is skipped.
    /// </summary>
    public async Task<bool> QueueAsync(
        int attemptId,
        int studentId,
        IFormFile snapshot,
        CancellationToken cancellationToken
    )
    {
        if (!options.Enabled)
        {
            throw ApiException.NotFound("AI webcam review is not enabled on this server.");
        }
        if (!SnapshotRules.FitsSizeLimit(snapshot.Length))
        {
            throw new ApiException(
                StatusCodes.Status413PayloadTooLarge,
                $"A snapshot can be at most {SnapshotRules.MaxSnapshotBytes} bytes."
            );
        }
        var image = await ReadAsync(snapshot, cancellationToken);
        if (!SnapshotRules.IsJpeg(image))
        {
            throw ApiException.BadRequest("The snapshot must be a JPEG image.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var attempt = await db.ExamAttempts.FindInProgressAsync(attemptId, studentId, now, cancellationToken);
        if (!attempt.RequireCamera)
        {
            throw ApiException.Conflict("This exam does not use the camera, so it has no AI webcam review.");
        }
        return queue.Writer.TryWrite(new SnapshotJob(attemptId, attempt.ExaminationId, image, now));
    }

    private static async Task<byte[]> ReadAsync(IFormFile snapshot, CancellationToken cancellationToken)
    {
        var image = new byte[snapshot.Length];
        await using var stream = snapshot.OpenReadStream();
        await stream.ReadExactlyAsync(image, cancellationToken);
        return image;
    }
}
