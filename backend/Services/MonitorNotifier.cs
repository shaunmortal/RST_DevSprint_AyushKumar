using ExamSphere.Api.Hubs;

using Microsoft.AspNetCore.SignalR;

namespace ExamSphere.Api.Services;

/// <summary>
/// Sends the live monitor's pushes through <see cref="MonitorHub"/>. Call after the change is committed. Pushes run in
/// the background: a request never waits for them, and a failed push is only logged. Nothing depends on a push
/// arriving: the monitor page also polls, and a student's next save reports an ended exam.
/// </summary>
public sealed partial class MonitorNotifier(
    IHubContext<MonitorHub> hub,
    TimeProvider clock,
    ILogger<MonitorNotifier> logger
)
{
    private readonly SignalThrottle throttle = new(clock);

    /// <summary>Tells the examiners watching the exam to re-read it now: an attempt started, ended or got a warning.</summary>
    public void ExamChanged(int examId) => _ = SendToExamAsync(examId, TimeSpan.Zero);

    /// <summary>
    /// The same for the frequent changes of one attempt (answer saves, activity events, camera clips), spaced out by
    /// <see cref="SignalThrottle"/>.
    /// </summary>
    public void AttemptUpdated(int examId, int attemptId)
    {
        if (throttle.Reserve(attemptId) is TimeSpan delay)
        {
            _ = SendToExamAsync(examId, delay);
        }
    }

    /// <summary>Shows the examiner's warning on the student's exam page.</summary>
    public void SendWarning(int attemptId, string message) =>
        _ = SendAsync(MonitorHub.AttemptGroup(attemptId), MonitorHub.ExaminerWarning, message);

    /// <summary>Closes the student's exam page with the examiner's reason.</summary>
    public void SendAttemptEnded(int attemptId, string reason) =>
        _ = SendAsync(MonitorHub.AttemptGroup(attemptId), MonitorHub.AttemptEnded, reason);

    private async Task SendToExamAsync(int examId, TimeSpan delay)
    {
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, clock);
        }
        await SendAsync(MonitorHub.ExamGroup(examId), MonitorHub.MonitorChanged, examId);
    }

    private async Task SendAsync(string group, string method, object argument)
    {
        try
        {
            await hub.Clients.Group(group).SendAsync(method, argument);
        }
        catch (Exception exception)
        {
            // Background push: nobody awaits it, so log instead of throwing.
            LogPushFailed(logger, method, group, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Live monitor push {Method} to {Group} failed")]
    private static partial void LogPushFailed(ILogger logger, string method, string group, Exception exception);
}
