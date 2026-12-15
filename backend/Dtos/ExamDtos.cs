using System.ComponentModel.DataAnnotations;

using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Dtos;

/// <summary>Create or update an exam. Times may use any UTC offset; they are stored as UTC.</summary>
public sealed record ExamRequest(
    [Required, StringLength(200, MinimumLength = 3)] string Title,
    [StringLength(2000)] string? Description,
    [Range(1, int.MaxValue)] int SubjectId,
    [Required] IReadOnlyList<int> QuestionIds,
    [Range(0, int.MaxValue)] int PassingMarks,
    [Required] DateTimeOffset? StartAt,
    [Required] DateTimeOffset? EndAt,
    [Range(1, 1440)] int? DurationMinutes,
    IReadOnlyList<int>? StudentIds,
    bool IsPublished,
    bool RequireCamera,
    [Range(0, MarkingLimits.MaxPenalty)] int WrongAnswerPenalty,
    [Range(0, MarkingLimits.MaxPenalty)] int UnansweredPenalty,
    bool ShuffleQuestions,
    bool ShuffleOptions
);

public static class MarkingLimits
{
    /// <summary>Largest number of marks an exam may take away per wrong or unanswered question.</summary>
    public const int MaxPenalty = 100;
}

public sealed record AssignStudentsRequest([Required] IReadOnlyList<int> StudentIds);

public sealed record PublishRequest([Required] bool? IsPublished);

public sealed record ExamSummaryDto(
    int Id,
    string Title,
    string SubjectName,
    ExamStatus Status,
    bool IsPublished,
    bool ResultsPublished,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    int? DurationMinutes,
    bool RequireCamera,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    int TotalMarks,
    int PassingMarks,
    int WrongAnswerPenalty,
    int UnansweredPenalty,
    int QuestionCount,
    int AssignedCount,
    int AttemptCount,
    string CreatedByName
);

public sealed record ExamQuestionDto(int QuestionId, string Text, int Marks, Difficulty Difficulty, int DisplayOrder);

public sealed record StudentSummaryDto(int Id, string FullName, string Email);

public sealed record ExamDetailDto(
    ExamSummaryDto Exam,
    string? Description,
    int SubjectId,
    IReadOnlyList<ExamQuestionDto> Questions,
    IReadOnlyList<StudentSummaryDto> Students
);
