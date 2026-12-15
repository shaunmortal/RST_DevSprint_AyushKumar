using System.ComponentModel.DataAnnotations;

using ExamSphere.Api.Models;

namespace ExamSphere.Api.Dtos;

public sealed record SubjectDto(int Id, string Name, string? Description, int QuestionCount);

public sealed record SubjectRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [StringLength(500)] string? Description
);

/// <summary>Examiner view of an option, including whether it is correct. Never sent to students.</summary>
public sealed record QuestionOptionDto(int Id, string Text, bool IsCorrect, int DisplayOrder);

/// <summary>Examiner/admin view of a question bank entry.</summary>
public sealed record QuestionDto(
    int Id,
    int SubjectId,
    string SubjectName,
    string Text,
    int Marks,
    Difficulty Difficulty,
    IReadOnlyList<QuestionOptionDto> Options,
    DateTime CreatedAtUtc
)
{
    public static QuestionDto From(Question question) =>
        new(
            question.Id,
            question.SubjectId,
            question.Subject.Name,
            question.Text,
            question.Marks,
            question.Difficulty,
            question
                .Options.OrderBy(o => o.DisplayOrder)
                .Select(o => new QuestionOptionDto(o.Id, o.Text, o.IsCorrect, o.DisplayOrder))
                .ToList(),
            question.CreatedAtUtc
        );
}

/// <summary>The outcome of a successful CSV import.</summary>
public sealed record QuestionImportResponse(int ImportedCount);

/// <summary>A problem found on one line of an imported CSV file (the header row is line 1).</summary>
public sealed record CsvLineError(int Line, string Message);

/// <summary>Create or update an MCQ: exactly 4 option texts plus the index (0-3) of the correct one.</summary>
public sealed record QuestionRequest(
    [Range(1, int.MaxValue)] int SubjectId,
    [Required, StringLength(2000, MinimumLength = 5)] string Text,
    [Range(1, 100)] int Marks,
    [Required] Difficulty? Difficulty,
    [Required] IReadOnlyList<string> Options,
    [Range(0, 3)] int CorrectOptionIndex
);
