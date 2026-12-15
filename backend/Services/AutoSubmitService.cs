using ExamSphere.Api.Data;
using ExamSphere.Api.Models;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>
/// Server-side deadline enforcement: every few seconds, finalizes in-progress attempts whose
/// deadline has passed, even if the student closed the browser or lost the connection.
/// The frontend countdown is display only.
/// </summary>
public sealed partial class AutoSubmitService(
    IServiceScopeFactory scopeFactory,
    MonitorNotifier notifier,
    TimeProvider clock,
    ILogger<AutoSubmitService> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private const int BatchSize = 100;

    // Many attempts can share one end time; keep going in the same tick, but stop at a bound so a
    // batch of attempts that keep failing cannot loop forever.
    private const int MaxBatchesPerTick = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                for (var batch = 0; batch < MaxBatchesPerTick; batch++)
                {
                    if (await FinalizeExpiredAttemptsAsync(stoppingToken) < BatchSize)
                    {
                        break;
                    }
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Keep the service alive (e.g. database briefly unavailable); the next tick retries.
                LogTickFailed(logger, exception);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Finalizes up to one batch of expired attempts and returns how many were found.</summary>
    private async Task<int> FinalizeExpiredAttemptsAsync(CancellationToken cancellationToken)
    {
        List<int> expiredIds;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = clock.GetUtcNow().UtcDateTime;
            expiredIds = await db
                .ExamAttempts.Where(a => a.Status == AttemptStatus.InProgress && a.DeadlineUtc <= now)
                .OrderBy(a => a.DeadlineUtc)
                .Select(a => a.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
        }

        foreach (var attemptId in expiredIds)
        {
            try
            {
                await FinalizeOneAsync(attemptId, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One broken attempt must not stop the others from being finalized.
                LogAttemptFailed(logger, attemptId, exception);
            }
        }
        return expiredIds.Count;
    }

    private async Task FinalizeOneAsync(int attemptId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var finalizer = scope.ServiceProvider.GetRequiredService<AttemptFinalizer>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var attempt = await finalizer.LockAsync(attemptId, cancellationToken);
        // Re-check under the lock: the student may have submitted a moment ago.
        if (attempt is null || attempt.Status != AttemptStatus.InProgress)
        {
            return;
        }

        await finalizer.FinalizeAsync(attempt, AttemptStatus.AutoSubmitted, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        notifier.ExamChanged(attempt.ExaminationId);
        LogAutoSubmitted(logger, attemptId);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Attempt {AttemptId} auto-submitted at its deadline")]
    private static partial void LogAutoSubmitted(ILogger logger, int attemptId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Auto-submit failed for attempt {AttemptId}")]
    private static partial void LogAttemptFailed(ILogger logger, int attemptId, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Auto-submit check failed; retrying on the next tick")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);
}
