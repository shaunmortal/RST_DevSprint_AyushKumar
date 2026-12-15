using ExamSphere.Api.Data;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>
/// What the live monitor lets an examiner (own exams) or an admin (every exam) do to a running attempt: send the
/// student a warning, or end the attempt early. Both lock the attempt row like a submit, are kept in the attempt's
/// timeline with who acted and the text the student saw, and are pushed to the student's exam page.
/// </summary>
public sealed class ExaminerActionService(
    AppDbContext db,
    AttemptFinalizer finalizer,
    MonitorNotifier notifier,
    TimeProvider clock
)
{
    private static readonly string InvalidTextMessage =
        $"Write 1 to {ExaminerActionRules.MaxTextLength} characters of plain text (line breaks are allowed).";

    private const string NotRunningMessage = "This attempt is no longer in progress.";

    /// <summary>Shows the student the warning now and keeps it in the attempt's timeline.</summary>
    public async Task WarnAsync(
        int attemptId,
        CurrentUser examiner,
        string message,
        CancellationToken cancellationToken
    )
    {
        var text = ExaminerActionRules.CleanText(message) ?? throw ApiException.BadRequest(InvalidTextMessage);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var attempt = await LockRunningAttemptAsync(attemptId, examiner, cancellationToken);

        db.ExamActivityLogs.Add(NewTimelineEntry(attempt.Id, ActivityType.ExaminerWarning, text, examiner));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        notifier.SendWarning(attempt.Id, text);
        notifier.ExamChanged(attempt.ExaminationId);
    }

    /// <summary>Ends the attempt now. The answers saved so far are marked exactly like a submit.</summary>
    public async Task EndAsync(int attemptId, CurrentUser examiner, string reason, CancellationToken cancellationToken)
    {
        var text = ExaminerActionRules.CleanText(reason) ?? throw ApiException.BadRequest(InvalidTextMessage);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var attempt = await LockRunningAttemptAsync(attemptId, examiner, cancellationToken);

        db.ExamActivityLogs.Add(NewTimelineEntry(attempt.Id, ActivityType.ExaminerEndedAttempt, text, examiner));
        // Saves the timeline entry together with the status and the result.
        await finalizer.FinalizeAsync(attempt, AttemptStatus.EndedByExaminer, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        notifier.SendAttemptEnded(attempt.Id, text);
        notifier.ExamChanged(attempt.ExaminationId);
    }

    /// <summary>The reason shown to the student when an examiner ended the attempt; null when nobody did.</summary>
    public Task<string?> EndReasonAsync(int attemptId, CancellationToken cancellationToken) =>
        db
            .ExamActivityLogs.Where(l => l.AttemptId == attemptId && l.EventType == ActivityType.ExaminerEndedAttempt)
            .Select(l => l.WarningShown)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Locks the attempt (call inside a transaction), so the action cannot overlap a save, a submit or the
    /// auto-submit. Attempts of exams the caller cannot see are "not found"; finished ones are a conflict.
    /// </summary>
    private async Task<ExamAttempt> LockRunningAttemptAsync(
        int attemptId,
        CurrentUser examiner,
        CancellationToken cancellationToken
    )
    {
        // Checked before locking, so nobody can hold a lock on other examiners' attempts.
        var visibleExamIds = db.Examinations.VisibleTo(examiner).Select(e => e.Id);
        var visible = await db.ExamAttempts.AnyAsync(
            a => a.Id == attemptId && visibleExamIds.Contains(a.ExaminationId),
            cancellationToken
        );
        var attempt = visible ? await finalizer.LockAsync(attemptId, cancellationToken) : null;
        if (attempt is null)
        {
            throw ApiException.NotFound($"Attempt {attemptId} was not found.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        return ExaminerActionRules.IsRunning(attempt.Status, attempt.DeadlineUtc, now)
            ? attempt
            : throw ApiException.Conflict(NotRunningMessage);
    }

    private ExamActivityLog NewTimelineEntry(int attemptId, ActivityType type, string text, CurrentUser examiner) =>
        new()
        {
            AttemptId = attemptId,
            EventType = type,
            WarningShown = text,
            ExaminerId = examiner.Id,
            RecordedAtUtc = clock.GetUtcNow().UtcDateTime,
        };
}
