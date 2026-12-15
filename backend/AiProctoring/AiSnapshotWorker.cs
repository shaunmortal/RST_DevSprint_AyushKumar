using System.Threading.Channels;

using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.AiProctoring;

/// <summary>
/// Reviews queued webcam snapshots with the AI classifier, at most MaxConcurrentRequests at a time, and records an
/// <see cref="ActivityType.AiFlag"/> event when a verdict flags something with medium or high confidence, then
/// tells the examiner's live monitor. Running apart from the upload keeps the exam screen fast and bounds the calls
/// whatever the number of students.
/// </summary>
public sealed partial class AiSnapshotWorker(
    Channel<SnapshotJob> queue,
    ISnapshotClassifier classifier,
    IServiceScopeFactory scopeFactory,
    MonitorNotifier notifier,
    AiProctoringOptions options,
    ILogger<AiSnapshotWorker> logger
) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Parallel.ForEachAsync(
            queue.Reader.ReadAllAsync(stoppingToken),
            new ParallelOptions
            {
                MaxDegreeOfParallelism = options.MaxConcurrentRequests,
                CancellationToken = stoppingToken,
            },
            ReviewAsync
        );

    private async ValueTask ReviewAsync(SnapshotJob job, CancellationToken stoppingToken)
    {
        try
        {
            var verdict = await ClassifyAsync(job, stoppingToken);
            if (verdict is not null && AiFlagRules.ShouldRecord(verdict))
            {
                await RecordFlagAsync(job, AiFlagRules.Details(verdict), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down: like the rest of the queue, this snapshot is dropped.
        }
        catch (OperationCanceledException)
        {
            LogTimedOut(logger, job.AttemptId, options.RequestTimeoutSeconds);
        }
        catch (Exception exception)
        {
            // One failed snapshot must not stop the others from being reviewed.
            LogReviewFailed(logger, job.AttemptId, exception);
        }
    }

    private async Task<SnapshotVerdict?> ClassifyAsync(SnapshotJob job, CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.RequestTimeoutSeconds));
        return await classifier.ClassifyAsync(job.Image, timeout.Token);
    }

    /// <summary>At the time the snapshot arrived, not when the review finished.</summary>
    private async Task RecordFlagAsync(SnapshotJob job, string details, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ExamActivityLogs.Add(
            new ExamActivityLog
            {
                AttemptId = job.AttemptId,
                EventType = ActivityType.AiFlag,
                Details = details,
                RecordedAtUtc = job.ReceivedAtUtc,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
        // Saved outside any request, so signal the monitor here, throttled like the browser's own events.
        notifier.AttemptUpdated(job.ExamId, job.AttemptId);
        LogFlagRecorded(logger, job.AttemptId);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "AI review flagged a snapshot of attempt {AttemptId}")]
    private static partial void LogFlagRecorded(ILogger logger, int attemptId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "AI review of a snapshot of attempt {AttemptId} took over {TimeoutSeconds} s and was skipped"
    )]
    private static partial void LogTimedOut(ILogger logger, int attemptId, int timeoutSeconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "AI review of a snapshot of attempt {AttemptId} failed")]
    private static partial void LogReviewFailed(ILogger logger, int attemptId, Exception exception);
}
