using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>A student's single attempt at an examination (one per student per exam).</summary>
public class ExamAttempt
{
    public int Id { get; set; }

    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public int StudentId { get; set; }
    public User Student { get; set; } = null!;

    public DateTime StartedAtUtc { get; set; }

    /// <summary>
    /// Server-calculated: the earlier of (start + duration) and the exam's end time.
    /// The attempt is finalized at this moment even if the browser is closed.
    /// </summary>
    public DateTime DeadlineUtc { get; set; }

    public DateTime? SubmittedAtUtc { get; set; }

    public AttemptStatus Status { get; set; }

    /// <summary>
    /// Random seed set at the start. When the exam shuffles, this student's question and option order is
    /// derived from it on every start or resume, so the order itself is never stored.
    /// </summary>
    public long ShuffleSeed { get; set; }

    /// <summary>PostgreSQL xmin row version: stops a manual submit and the auto-finalizer both finalizing.</summary>
    [Timestamp]
    public uint Version { get; set; }

    public List<StudentAnswer> Answers { get; set; } = [];

    public ExamResult? Result { get; set; }
}

public class StudentAnswer
{
    public int Id { get; set; }

    public int AttemptId { get; set; }

    public int QuestionId { get; set; }

    /// <summary>Null when the student cleared their answer or only marked the question for review.</summary>
    public int? SelectedOptionId { get; set; }

    /// <summary>The student flagged the question to come back to it. A reminder only: it never changes the score.</summary>
    public bool MarkedForReview { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}

public class ExamResult
{
    public int Id { get; set; }

    public int AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    public int TotalMarks { get; set; }

    public int ObtainedMarks { get; set; }

    public decimal Percentage { get; set; }

    public bool IsPassed { get; set; }

    public int CorrectCount { get; set; }

    public int WrongCount { get; set; }

    public int UnansweredCount { get; set; }

    public DateTime EvaluatedAtUtc { get; set; }
}
