using System.ComponentModel.DataAnnotations;

using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Dtos;

/// <summary>
/// A browser event reported by the exam page. The server time of receipt is what counts. The JSON converter refuses
/// numbers and lists of names (Configuration/EnumSetup.cs), and EnumDataType refuses any other value that is no event
/// type: storing one would break the live monitor and the dashboard for the examiner.
/// </summary>
public sealed record ActivityRequest(
    [Required, EnumDataType(typeof(ActivityType))] ActivityType? EventType,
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
    DateTime? ClientTimeUtc,
    string? ExaminerName
);

/// <summary>A warning from the examiner, shown on the student's exam page until they acknowledge it.</summary>
public sealed record ExaminerWarningRequest(
    [Required, StringLength(ExaminerActionRules.MaxTextLength)] string? Message
);

/// <summary>Why the examiner ends the attempt early. Shown to the student and kept in the attempt's timeline.</summary>
public sealed record EndAttemptRequest([Required, StringLength(ExaminerActionRules.MaxTextLength)] string? Reason);

/// <summary>
/// One assigned student in the live exam monitor. LastCameraClipAtUtc is when the latest clip arrived and
/// ServerNowUtc is when this response was made, both by the server clock, so the page can tell that video
/// stopped arriving without trusting the student's or the examiner's device clock. ReviewPriority and
/// ReviewReasons come from <see cref="IntegrityReview"/>: they rank whom to review first and never change marks.
/// </summary>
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
    DateTime? LastEventAtUtc,
    int CameraClipCount,
    DateTime? LastCameraClipAtUtc,
    int IdentityPhotoCount,
    DateTime ServerNowUtc,
    ReviewPriority ReviewPriority,
    IReadOnlyList<ActivityType> ReviewReasons
);

/// <summary>An uploaded camera clip. The times are the recording span as accepted by the server.</summary>
public sealed record UploadCameraClipResponse(long Id, DateTime RecordedFromUtc, DateTime RecordedToUtc, int SizeBytes);

/// <summary>A camera clip in the examiner's list, without the video (fetched one clip at a time).</summary>
public sealed record CameraClipDto(
    long Id,
    DateTime RecordedFromUtc,
    DateTime RecordedToUtc,
    int SizeBytes,
    string ContentType
);

/// <summary>An identity photo from the pre-exam check, without the image (fetched one pose at a time).</summary>
public sealed record IdentityPhotoDto(IdentityPose Pose, int SizeBytes, DateTime CapturedAtUtc);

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
