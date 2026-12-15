using System.ComponentModel.DataAnnotations;

namespace Invigilo.Api.Security;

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
    /// Password changes per user. Counted per account and not per address, so a stolen token cannot be used to
    /// guess the current password from many addresses.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = PositiveNumberMessage)]
    public int PasswordChangesPerMinute { get; set; } = 5;

    /// <summary>
    /// Webcam clips per student. A clip ends about every 30 seconds; the headroom lets offline clips catch up.
    /// The one identity photo upload of the pre-exam check counts against the same limit.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = PositiveNumberMessage)]
    public int CameraClipsPerMinute { get; set; } = 12;

    /// <summary>
    /// Answer saves per student. Answers are saved 0.8 s after the last click, one request at a time, but each
    /// review-mark change is sent at once on its own, and "Mark for Review &amp; Next" saves without the delay. A
    /// student clicking that about three times a second can pass 120 within a minute; a refused save is retried
    /// every 5 s until the window resets.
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
