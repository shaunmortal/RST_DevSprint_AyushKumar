using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// An event recorded during an attempt: a browser event (tab switch, fullscreen exit, copy/paste...) or a flag
/// from the server's AI webcam review.
/// Best-effort review signal for examiners; it never changes marks automatically.
/// </summary>
public class ExamActivityLog
{
    public long Id { get; set; }

    public int AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    public ActivityType EventType { get; set; }

    [MaxLength(500)]
    public string? Details { get; set; }

    /// <summary>The warning text shown to the student, if one was shown.</summary>
    [MaxLength(300)]
    public string? WarningShown { get; set; }

    /// <summary>How long the student was away (tab hidden / window blurred), when known.</summary>
    public int? DurationSeconds { get; set; }

    /// <summary>Server receive time. Authoritative.</summary>
    public DateTime RecordedAtUtc { get; set; }

    /// <summary>Time reported by the browser. Informational only; device clocks can be wrong.</summary>
    public DateTime? ClientTimeUtc { get; set; }
}
