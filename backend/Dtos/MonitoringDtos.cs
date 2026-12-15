using System.ComponentModel.DataAnnotations;

using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Dtos;

/// <summary>A browser event reported by the exam page. The server time of receipt is what counts.</summary>
public sealed record ActivityRequest(
    [Required] ActivityType? EventType,
    [StringLength(500)] string? Details,
    [StringLength(300)] string? WarningShown,
    [Range(0, 86_400)] int? DurationSeconds,
    DateTimeOffset? ClientTime
);

public sealed record ActivityLogDto(
    long Id,
    int AttemptId,
    int ExamId,
    string ExamTitle,
    int StudentId,
    string StudentName,
    string StudentEmail,
    ActivityType EventType,
    string? Details,
    string? WarningShown,
    int? DurationSeconds,
    DateTime RecordedAtUtc,
    DateTime? ClientTimeUtc
);

/// <summary>One assigned student in the live exam monitor.</summary>
public sealed record StudentMonitorDto(
    int StudentId,
    string StudentName,
    string StudentEmail,
    int? AttemptId,
    AttemptStatus? AttemptStatus,
    DateTime? StartedAtUtc,
    DateTime? DeadlineUtc,
    DateTime? SubmittedAtUtc,
    int AnsweredCount,
    int QuestionCount,
    IReadOnlyDictionary<ActivityType, int> EventCounts,
    DateTime? LastEventAtUtc
);

public sealed record ExamStatsDto(
    int ExamId,
    string Title,
    ExamStatus Status,
    int AssignedCount,
    int StartedCount,
    int SubmittedCount,
    int PassedCount,
    int FailedCount,
    decimal? AveragePercentage
);

/// <summary>TotalExaminers is only filled for admins; examiners see their own exams and students only.</summary>
public sealed record DashboardDto(
    int? TotalExaminers,
    int TotalStudents,
    int TotalExams,
    int UpcomingExams,
    int ActiveExams,
    int CompletedExams,
    IReadOnlyDictionary<ActivityType, int> EventCounts,
    IReadOnlyList<ExamStatsDto> Exams
);
