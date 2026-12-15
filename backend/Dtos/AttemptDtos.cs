using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Dtos;

/// <summary>
/// An exam assigned to the logged-in student, with their attempt state if they started.
/// AiSnapshotIntervalSeconds is null unless the exam's webcam snapshots get the server's AI review.
/// </summary>
public sealed record StudentExamDto(
    int ExamId,
    string Title,
    string? Description,
    string SubjectName,
    ExamStatus Status,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    int? DurationMinutes,
    bool RequireCamera,
    int? AiSnapshotIntervalSeconds,
    int TotalMarks,
    int PassingMarks,
    int WrongAnswerPenalty,
    int UnansweredPenalty,
    int QuestionCount,
    int? AttemptId,
    AttemptStatus? AttemptStatus,
    DateTime? DeadlineUtc,
    bool ResultsPublished
);

/// <summary>Option as shown to a student: no IsCorrect flag.</summary>
public sealed record AttemptOptionDto(int Id, string Text);

/// <summary>One question as shown to a student. DisplayOrder is its position on this student's paper (1, 2, 3...).</summary>
public sealed record AttemptQuestionDto(
    int QuestionId,
    int DisplayOrder,
    string Text,
    int Marks,
    IReadOnlyList<AttemptOptionDto> Options,
    int? SelectedOptionId,
    bool MarkedForReview
);

/// <summary>
/// Everything the exam screen needs, including saved answers so the page can be refreshed.
/// ServerNowUtc lets the browser correct its countdown for a wrong device clock.
/// AiSnapshotIntervalSeconds: how often to send a webcam snapshot for AI review, or null when it is off.
/// Questions and options are in this student's order, which is shuffled when the exam asks for it.
/// IdentityPhotosTaken tells a resumed camera exam to skip the photo step of the pre-exam check.
/// </summary>
public sealed record AttemptDto(
    int AttemptId,
    int ExamId,
    string Title,
    string? Instructions,
    AttemptStatus Status,
    DateTime StartedAtUtc,
    DateTime DeadlineUtc,
    DateTime ServerNowUtc,
    bool RequireCamera,
    int? AiSnapshotIntervalSeconds,
    bool IdentityPhotosTaken,
    int WrongAnswerPenalty,
    int UnansweredPenalty,
    IReadOnlyList<AttemptQuestionDto> Questions
);

/// <summary>
/// One question in a save request. <see cref="SelectedOptionId"/> sets the answer and null clears it; leave it
/// out to keep the saved answer, e.g. when only marking for review. <see cref="MarkedForReview"/> null or left
/// out keeps the saved mark.
/// </summary>
public sealed record AnswerItem
{
    [Range(1, int.MaxValue)]
    public int QuestionId { get; init; }

    public int? SelectedOptionId
    {
        get;
        init
        {
            field = value;
            ChangesAnswer = true;
        }
    }

    public bool? MarkedForReview { get; init; }

    /// <summary>
    /// True when the request contained selectedOptionId, even as null. The JSON reader only sets properties
    /// that are present, which is how "keep the answer" differs from "clear the answer".
    /// </summary>
    [JsonIgnore]
    public bool ChangesAnswer { get; private init; }
}

/// <summary>One or more answers. Several at once lets the browser sync answers saved while offline.</summary>
public sealed record SaveAnswersRequest(
    [Required, MinLength(1), MaxLength(ExamLimits.MaxQuestions)] IReadOnlyList<AnswerItem> Answers
);

public sealed record SaveAnswersResponse(int SavedCount, DateTime ServerNowUtc, DateTime DeadlineUtc);

public sealed record ResultDto(
    int AttemptId,
    int ExamId,
    string ExamTitle,
    int StudentId,
    string StudentName,
    string StudentEmail,
    AttemptStatus Status,
    DateTime StartedAtUtc,
    DateTime? SubmittedAtUtc,
    int TotalMarks,
    int PassingMarks,
    int ObtainedMarks,
    decimal Percentage,
    bool IsPassed,
    int CorrectCount,
    int WrongCount,
    int UnansweredCount
);

/// <summary>Result is null until the examiner publishes results.</summary>
public sealed record SubmitResponse(AttemptStatus Status, DateTime SubmittedAtUtc, ResultDto? Result);
