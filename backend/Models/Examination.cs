using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

public class Examination
{
    public int Id { get; set; }

    [MaxLength(200)]
    public required string Title { get; set; }

    [MaxLength(2000)]
    public string? Description { get; set; }

    public int SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    /// <summary>The examiner who manages this exam.</summary>
    public int CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;

    /// <summary>Sum of the selected questions' marks, recalculated whenever the question list changes.</summary>
    public int TotalMarks { get; set; }

    public int PassingMarks { get; set; }

    /// <summary>Marks taken away for each wrong answer (negative marking). Zero by default.</summary>
    public int WrongAnswerPenalty { get; set; }

    /// <summary>Marks taken away for each unanswered question. Zero by default.</summary>
    public int UnansweredPenalty { get; set; }

    public DateTime StartAtUtc { get; set; }

    public DateTime EndAtUtc { get; set; }

    /// <summary>Optional per-student time limit. Null means students get until <see cref="EndAtUtc"/>.</summary>
    public int? DurationMinutes { get; set; }

    /// <summary>Unpublished exams are invisible to students.</summary>
    public bool IsPublished { get; set; }

    /// <summary>Students can see their result only after the examiner publishes results.</summary>
    public bool ResultsPublished { get; set; }

    /// <summary>Students must keep their webcam on; the browser uploads short clips for the examiner.</summary>
    public bool RequireCamera { get; set; }

    /// <summary>Each student gets the questions in their own random order.</summary>
    public bool ShuffleQuestions { get; set; }

    /// <summary>Each student gets the options of every question in their own random order.</summary>
    public bool ShuffleOptions { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public List<ExamQuestion> Questions { get; set; } = [];

    public List<ExamAssignment> Assignments { get; set; } = [];
}

public class ExamQuestion
{
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public int DisplayOrder { get; set; }
}

public class ExamAssignment
{
    public int ExaminationId { get; set; }
    public Examination Examination { get; set; } = null!;

    public int StudentId { get; set; }
    public User Student { get; set; } = null!;

    public DateTime AssignedAtUtc { get; set; }
}
