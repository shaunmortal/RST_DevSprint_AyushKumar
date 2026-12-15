using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Security;

/// <summary>
/// Requests allowed per fixed one-minute window, bound from the "RateLimits" configuration section (for example the
/// environment variable <c>RateLimits__LoginPerMinute=60</c>) and validated when the API starts.
/// </summary>
public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimits";
    private const string PositiveNumberMessage = "RateLimits:{0} must be a positive number.";

    /// <summary>
    /// Login attempts per client IP address, against password guessing. Students behind one network address
    /// (a school lab) share it, so raise it for a large exam.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = PositiveNumberMessage)]
    public int LoginPerMinute { get; set; } = 10;

    /// <summary>
    /// Webcam clips per student. A clip ends about every 30 seconds; the headroom lets offline clips catch up.
    /// The one identity photo upload of the pre-exam check counts against the same limit.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = PositiveNumberMessage)]
    public int CameraClipsPerMinute { get; set; } = 12;

    /// <summary>
    /// Answer saves per student. The exam page saves 0.8 s after the last click and one request at a time, so one tab
    /// sends at most about 75 a minute even when clicking non-stop; 120 leaves room for a second tab and retries.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = PositiveNumberMessage)]
    public int AnswerSavesPerMinute { get; set; } = 120;

    /// <summary>
    /// Browser activity events per student. An honest student causes a few in a whole exam; one a second for a full
    /// minute takes a script or a held-down key, and this caps one student's log at 3,600 rows an hour.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = PositiveNumberMessage)]
    public int ActivityEventsPerMinute { get; set; } = 60;

    /// <summary>
    /// Warnings and early ends per examiner or admin from the live monitor: plenty for a busy exam hall, too few to
    /// flood a student.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = PositiveNumberMessage)]
    public int ExaminerActionsPerMinute { get; set; } = 20;
}
