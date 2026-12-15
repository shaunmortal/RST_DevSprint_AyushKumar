using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// One entry of an attempt's timeline: a browser event (tab switch, fullscreen exit, copy/paste...), which is a
/// best-effort review signal that never changes marks, a flag from the server's AI webcam review, or an examiner's
/// action (a warning, ending the exam early).
/// </summary>
public class ExamActivityLog
{
    public long Id { get; set; }

    public int AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    public ActivityType EventType { get; set; }

    [MaxLength(500)]
    public string? Details { get; set; }

    /// <summary>
    /// The text shown to the student, if any: the browser's warning, the examiner's warning, or the examiner's
    /// reason for ending the exam.
    /// </summary>
    [MaxLength(300)]
    public string? WarningShown { get; set; }

    /// <summary>How long the student was away (tab hidden / window blurred), when known.</summary>
    public int? DurationSeconds { get; set; }

    /// <summary>Server receive time. Authoritative.</summary>
    public DateTime RecordedAtUtc { get; set; }

    /// <summary>Time reported by the browser. Informational only; device clocks can be wrong.</summary>
    public DateTime? ClientTimeUtc { get; set; }

    /// <summary>The examiner or admin who sent the warning or ended the exam; null for browser events.</summary>
    public int? ExaminerId { get; set; }
    public User? Examiner { get; set; }
}
