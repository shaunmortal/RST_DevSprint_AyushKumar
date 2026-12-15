using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>A multiple-choice question in an examiner's question bank.</summary>
public class Question
{
    public int Id { get; set; }

    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    [MaxLength(2000)]
    public required string Text { get; set; }

    public int Marks { get; set; }

    public Difficulty Difficulty { get; set; }

    /// <summary>The examiner who owns this question. Examiners only manage their own questions.</summary>
    public int CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;

    public DateTime CreatedAtUtc { get; set; }

    public List<QuestionOption> Options { get; set; } = [];
}

/// <summary>One of the four answer options. <see cref="IsCorrect"/> never leaves the server for students.</summary>
public class QuestionOption
{
    public int Id { get; set; }

    public int QuestionId { get; set; }

    [MaxLength(500)]
    public required string Text { get; set; }

    public bool IsCorrect { get; set; }

    public int DisplayOrder { get; set; }
}
