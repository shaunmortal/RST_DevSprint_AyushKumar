using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

/// <summary>
/// About 30 seconds of webcam video recorded during an attempt, stored as one complete, playable file.
/// Evidence for the examiner to review, like the activity log; it never changes marks.
/// </summary>
public class CameraClip
{
    public long Id { get; set; }

    public int AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    /// <summary>The browser's start time, kept inside the attempt by the server; device clocks can be wrong.</summary>
    public DateTime RecordedFromUtc { get; set; }

    /// <summary>Never later than the end of the attempt or the server time at which the clip arrived.</summary>
    public DateTime RecordedToUtc { get; set; }

    /// <summary>Server receive time. Clips recorded while offline arrive later than they were recorded.</summary>
    public DateTime ReceivedAtUtc { get; set; }

    /// <summary>As sent by the browser, e.g. "video/webm;codecs=vp8".</summary>
    [MaxLength(100)]
    public required string ContentType { get; set; }

    public int SizeBytes { get; set; }

    /// <summary>The video itself. List queries select the other columns only, so this is read only for playback.</summary>
    public required byte[] Data { get; set; }
}
