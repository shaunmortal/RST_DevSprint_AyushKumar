using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;
using ExamSphere.Api.Security;

using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

/// <summary>Summary numbers for the admin and examiner dashboards, scoped to the exams the user can see.</summary>
public sealed class DashboardService(AppDbContext db, TimeProvider clock)
{
    public async Task<DashboardDto> GetAsync(CurrentUser user, CancellationToken cancellationToken)
    {
        var isAdmin = user.Role == UserRole.Admin;
        var exams = db.Examinations.AsNoTracking().VisibleTo(user);
        var examIds = exams.Select(e => e.Id);

        var examStats = await ExamStatsAsync(exams, cancellationToken);
        var totalStudents = isAdmin
            ? await db.Users.CountAsync(u => u.Role == UserRole.Student, cancellationToken)
            : await db
                .ExamAssignments.Where(a => examIds.Contains(a.ExaminationId))
                .Select(a => a.StudentId)
                .Distinct()
                .CountAsync(cancellationToken);
        int? totalExaminers = isAdmin
            ? await db.Users.CountAsync(u => u.Role == UserRole.Examiner, cancellationToken)
            : null;
        var eventCounts = await db
            .ExamActivityLogs.Where(l => examIds.Contains(l.Attempt.ExaminationId))
            .GroupBy(l => l.EventType)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return new DashboardDto(
            totalExaminers,
            totalStudents,
            examStats.Count,
            examStats.Count(e => e.Status == ExamStatus.Upcoming),
            examStats.Count(e => e.Status == ExamStatus.Active),
            examStats.Count(e => e.Status == ExamStatus.Completed),
            MonitoringService.CountByType(eventCounts.Select(e => (e.Key, e.Count))),
            examStats
        );
    }

    private async Task<List<ExamStatsDto>> ExamStatsAsync(
        IQueryable<Examination> exams,
        CancellationToken cancellationToken
    )
    {
        var rows = await exams
            .OrderByDescending(e => e.StartAtUtc)
            .Select(e => new
            {
                e.Id,
                e.Title,
                e.StartAtUtc,
                e.EndAtUtc,
                Assigned = e.Assignments.Count,
                Started = db.ExamAttempts.Count(a => a.ExaminationId == e.Id),
                Submitted = db.ExamAttempts.Count(a =>
                    a.ExaminationId == e.Id && a.Status != AttemptStatus.InProgress
                ),
                Passed = db.ExamResults.Count(r => r.Attempt.ExaminationId == e.Id && r.IsPassed),
                Failed = db.ExamResults.Count(r => r.Attempt.ExaminationId == e.Id && !r.IsPassed),
                Average = db
                    .ExamResults.Where(r => r.Attempt.ExaminationId == e.Id)
                    .Average(r => (decimal?)r.Percentage),
            })
            .ToListAsync(cancellationToken);

        var now = clock.GetUtcNow().UtcDateTime;
        return rows.ConvertAll(r => new ExamStatsDto(
            r.Id,
            r.Title,
            ExamSchedule.StatusAt(r.StartAtUtc, r.EndAtUtc, now),
            r.Assigned,
            r.Started,
            r.Submitted,
            r.Passed,
            r.Failed,
            r.Average is null ? null : Math.Round(r.Average.Value, 2)
        ));
    }
}
