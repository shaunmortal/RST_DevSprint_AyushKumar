using System.Diagnostics.CodeAnalysis;

using ExamSphere.Api.Models;

using Microsoft.Net.Http.Headers;

namespace ExamSphere.Api.Services;

/// <summary>
/// Pure rules for webcam clips, with no database access so they are easy to unit test.
/// Like every other time check, they use the server clock, never the student's device clock.
/// </summary>
public static class CameraClipRules
{
    public const int MaxClipBytes = 3 * 1024 * 1024;
    public const int MinDurationMs = 1000;
    public const int MaxDurationMs = 120_000;
    public const int MaxContentTypeLength = 100;

    // A student can only fill their own attempt, but these bound how much storage one attempt can use.
    // The browser records a clip every 30 seconds. Four per minute of the attempt's planned length, plus a margin,
    // also covers the short clips cut by reloads and camera restarts, so an honest student never reaches the count.
    public const int MaxClipsPerPlannedMinute = 4;
    public const int ExtraClipsPerAttempt = 40;

    // A fixed total: about 7.5 hours of video at the exam page's 120 kbit/s. Scale it with the planned length,
    // like the clip count, if camera exams ever get longer than that.
    public const long MaxBytesPerAttempt = 400L * 1024 * 1024;

    /// <summary>A clip recorded just before the end, or queued while offline, arrives after the submit.</summary>
    public static readonly TimeSpan LateUploadWindow = TimeSpan.FromMinutes(10);

    private static readonly string[] AllowedMediaTypes = ["video/webm", "video/mp4"];

    /// <summary>
    /// video/webm or video/mp4, with optional parameters such as ";codecs=vp8". The whole value must be a
    /// valid HTTP media type because it is sent back as the Content-Type when the clip is played.
    /// </summary>
    public static bool IsAllowedContentType([NotNullWhen(true)] string? contentType) =>
        contentType is { Length: <= MaxContentTypeLength }
        && MediaTypeHeaderValue.TryParse(contentType, out var parsed)
        && AllowedMediaTypes.Contains(parsed.MediaType.Value, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The content type to store and send back when the clip is played, or null when it is not an allowed video
    /// type. MediaRecorder reports a clip with sound as video/webm;codecs=vp8,opus, but an unquoted list is not a
    /// valid HTTP header value, so that codecs parameter is stored quoted: video/webm;codecs="vp8,opus".
    /// </summary>
    public static string? NormalizeContentType(string? contentType)
    {
        if (IsAllowedContentType(contentType))
        {
            return contentType;
        }
        var quoted = QuoteCodecsList(contentType);
        return IsAllowedContentType(quoted) ? quoted : null;
    }

    /// <summary>Clips are accepted while the attempt runs and for <see cref="LateUploadWindow"/> after it was submitted.</summary>
    public static bool AcceptsClips(AttemptStatus status, DateTime? submittedAtUtc, DateTime nowUtc) =>
        status == AttemptStatus.InProgress
        || (submittedAtUtc is DateTime submitted && nowUtc <= submitted + LateUploadWindow);

    /// <summary>
    /// The time span a clip covers, kept inside the attempt so that a wrong device clock or a clip that arrives
    /// late cannot move it outside. The attempt ends at attemptEndUtc (the submit time, or the deadline while it
    /// is in progress) or now, whichever is earlier. The clip ends by then, and the browser's start time is kept
    /// between the attempt start and that end minus the duration.
    /// </summary>
    public static (DateTime FromUtc, DateTime ToUtc) RecordedSpan(
        DateTime startedAtUtc,
        int durationMs,
        DateTime attemptStartedAtUtc,
        DateTime attemptEndUtc,
        DateTime nowUtc
    )
    {
        var endUtc = Earlier(attemptEndUtc, nowUtc);
        var fromUtc = Later(Earlier(startedAtUtc, endUtc.AddMilliseconds(-durationMs)), attemptStartedAtUtc);
        return (fromUtc, Earlier(fromUtc.AddMilliseconds(durationMs), endUtc));
    }

    /// <summary>Whether one more clip fits the attempt; plannedLength is its deadline minus its start.</summary>
    public static bool IsWithinAttemptLimits(
        TimeSpan plannedLength,
        int savedClipCount,
        long savedBytes,
        int newClipBytes
    ) =>
        savedClipCount < (Math.Ceiling(plannedLength.TotalMinutes) * MaxClipsPerPlannedMinute) + ExtraClipsPerAttempt
        && savedBytes + newClipBytes <= MaxBytesPerAttempt;

    /// <summary>Quotes the value of the codecs parameter; null when there is no unquoted value.</summary>
    private static string? QuoteCodecsList(string? contentType)
    {
        const string codecs = "codecs=";
        var index = contentType?.IndexOf(codecs, StringComparison.OrdinalIgnoreCase) ?? -1;
        if (index < 0)
        {
            return null;
        }
        var valueStart = index + codecs.Length;
        var value = contentType![valueStart..].Trim();
        return value.Length == 0 || value.Contains('"') || value.Contains(';')
            ? null
            : $"{contentType[..valueStart]}\"{value}\"";
    }

    private static DateTime Earlier(DateTime first, DateTime second) => first < second ? first : second;

    private static DateTime Later(DateTime first, DateTime second) => first > second ? first : second;
}
