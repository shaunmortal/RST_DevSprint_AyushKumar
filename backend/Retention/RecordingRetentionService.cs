namespace Invigilo.Api.Retention;

/// <summary>Runs <see cref="RecordingCleaner"/> when the API starts and then once an hour.</summary>
public sealed partial class RecordingRetentionService(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    ILogger<RecordingRetentionService> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var cleaner = scope.ServiceProvider.GetRequiredService<RecordingCleaner>();
                var deleted = await cleaner.DeleteExpiredAsync(stoppingToken);
                if (deleted is not { CameraClips: 0, IdentityPhotos: 0 })
                {
                    LogDeleted(logger, deleted.CameraClips, deleted.IdentityPhotos);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Keep the service alive (e.g. database briefly unavailable); the next tick retries.
                LogFailed(logger, exception);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Recording retention: deleted {CameraClips} camera clips and {IdentityPhotos} identity photos"
    )]
    private static partial void LogDeleted(ILogger logger, int cameraClips, int identityPhotos);

    [LoggerMessage(Level = LogLevel.Error, Message = "Recording retention failed; retrying on the next tick")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
