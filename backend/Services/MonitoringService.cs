using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Errors;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>
/// Activity logs: browser events, which are best-effort review signals only (they never change marks and do not
/// prove or prevent cheating), and the examiner's actions. Examiners see logs of their own exams, admins see all.
/// </summary>
public sealed class MonitoringService(AppDbContext db, MonitorNotifier notifier, TimeProvider clock)
{
    private const int MaxLogsPerRequest = 1000;

    public async Task RecordAsync(
        int attemptId,
        int studentId,
        ActivityRequest request,
        CancellationToken cancellationToken
    )
    {
        var eventType = request.EventType!.Value;
        if (!ExaminerActionRules.StudentCanReport(eventType))
        {
            throw ApiException.BadRequest($"'{eventType}' is not a browser event that can be recorded.");
        }

        var attempt =
            await db
                .ExamAttempts.AsNoTracking()
                .Where(a => a.Id == attemptId && a.StudentId == studentId)
                .Select(a => new { a.ExaminationId, a.Status, a.DeadlineUtc })
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw ApiException.NotFound($"Attempt {attemptId} was not found.");
        var now = clock.GetUtcNow().UtcDateTime;
        // After the deadline the attempt is closed even if the auto-submit tick has not run yet.
        if (attempt.Status != AttemptStatus.InProgress || now >= attempt.DeadlineUtc)
        {
            throw ApiException.Conflict("Activity can only be recorded while the exam is in progress.");
        }

        db.ExamActivityLogs.Add(
            new ExamActivityLog
            {
                AttemptId = attemptId,
                EventType = eventType,
                Details = request.Details?.Trim(),
                WarningShown = request.WarningShown?.Trim(),
                DurationSeconds = request.DurationSeconds,
                RecordedAtUtc = now,
                ClientTimeUtc = request.ClientTime?.UtcDateTime,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
        notifier.AttemptUpdated(attempt.ExaminationId, attemptId);
    }

    /// <summary>Most recent first, at most 1000 rows. Filter by exam, student or attempt.</summary>
    public Task<List<ActivityLogDto>> LogsAsync(
        CurrentUser user,
        int? examId,
        int? studentId,
        int? attemptId,
        CancellationToken cancellationToken
    )
    {
        var visibleExamIds = db.Examinations.VisibleTo(user).Select(e => e.Id);
        var logs = db.ExamActivityLogs.AsNoTracking().Where(l => visibleExamIds.Contains(l.Attempt.ExaminationId));
        if (examId is not null)
        {
            logs = logs.Where(l => l.Attempt.ExaminationId == examId);
        }
        if (studentId is not null)
        {
            logs = logs.Where(l => l.Attempt.StudentId == studentId);
        }
        if (attemptId is not null)
        {
            logs = logs.Where(l => l.AttemptId == attemptId);
        }

        return logs.OrderByDescending(l => l.RecordedAtUtc)
            .Take(MaxLogsPerRequest)
            .Select(l => new ActivityLogDto(
                l.Id,
                l.AttemptId,
                l.Attempt.ExaminationId,
                l.Attempt.Examination.Title,
                l.Attempt.StudentId,
                l.Attempt.Student.FullName,
                l.Attempt.Student.Email,
                l.EventType,
                l.Details,
                l.WarningShown,
                l.DurationSeconds,
                l.RecordedAtUtc,
                l.ClientTimeUtc,
                l.Examiner != null ? l.Examiner.FullName : null
            ))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Live view of one exam: every assigned student, their progress, event, camera clip and identity photo
    /// counts, and a review priority computed from the event counts.
    /// </summary>
    public async Task<List<StudentMonitorDto>> ExamMonitorAsync(
        int examId,
        CurrentUser user,
        CancellationToken cancellationToken
    )
    {
        var questionCount =
            await db
                .Examinations.VisibleTo(user)
                .Where(e => e.Id == examId)
                .Select(e => (int?)e.Questions.Count)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw ApiException.NotFound($"Exam {examId} was not found.");

        var students = await db
            .ExamAssignments.AsNoTracking()
            .Where(a => a.ExaminationId == examId)
            .OrderBy(a => a.Student.FullName)
            .Select(a => new { a.StudentId, a.Student.FullName, a.Student.Email })
            .ToListAsync(cancellationToken);
        var attempts = await db
            .ExamAttempts.AsNoTracking()
            .Where(a => a.ExaminationId == examId)
            .Select(a => new
            {
                a.Id,
                a.StudentId,
                a.Status,
                a.StartedAtUtc,
                a.DeadlineUtc,
                a.SubmittedAtUtc,
                Answered = a.Answers.Count(x => x.SelectedOptionId != null),
            })
            .ToDictionaryAsync(a => a.StudentId, cancellationToken);
        var events = await db
            .ExamActivityLogs.Where(l => l.Attempt.ExaminationId == examId)
            .GroupBy(l => new { l.AttemptId, l.EventType })
            .Select(g => new
            {
                g.Key.AttemptId,
                g.Key.EventType,
                Count = g.Count(),
                Last = g.Max(l => l.RecordedAtUtc),
            })
            .ToListAsync(cancellationToken);
        // Counted in the database: the clip videos themselves are never loaded here. The latest receive time,
        // not the recorded span, tells whether video is still arriving: it is the server's clock, not the device's.
        var clips = await db
            .CameraClips.Where(c => c.Attempt.ExaminationId == examId)
            .GroupBy(c => c.AttemptId)
            .Select(g => new
            {
                AttemptId = g.Key,
                Count = g.Count(),
                Last = g.Max(c => c.ReceivedAtUtc),
            })
            .ToDictionaryAsync(c => c.AttemptId, cancellationToken);
        // Counted in the database too, without loading the images.
        var photos = await db
            .IdentityPhotos.Where(p => p.Attempt.ExaminationId == examId)
            .GroupBy(p => p.AttemptId)
            .Select(g => new { AttemptId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(p => p.AttemptId, p => p.Count, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;

        return students.ConvertAll(student =>
        {
            var attempt = attempts.GetValueOrDefault(student.StudentId);
            var own = events.Where(e => e.AttemptId == attempt?.Id).ToList();
            var camera = attempt is null ? null : clips.GetValueOrDefault(attempt.Id);
            var counts = CountByType(own.Select(e => (e.EventType, e.Count)));
            var review = IntegrityReview.Assess(counts);
            return new StudentMonitorDto(
                student.StudentId,
                student.FullName,
                student.Email,
                attempt?.Id,
                attempt?.Status,
                attempt?.StartedAtUtc,
                attempt?.DeadlineUtc,
                attempt?.SubmittedAtUtc,
                attempt?.Answered ?? 0,
                questionCount,
                counts,
                own.Count == 0 ? null : own.Max(e => e.Last),
                camera?.Count ?? 0,
                camera?.Last,
                attempt is null ? 0 : photos.GetValueOrDefault(attempt.Id),
                now,
                review.Priority,
                review.Reasons
            );
        });
    }

    /// <summary>Counts for every event type, including zeros, so the UI always gets the same keys.</summary>
    public static Dictionary<ActivityType, int> CountByType(IEnumerable<(ActivityType Type, int Count)> counts)
    {
        var result = Enum.GetValues<ActivityType>().ToDictionary(type => type, _ => 0);
        foreach (var (type, count) in counts)
        {
            result[type] += count;
        }
        return result;
    }
}
