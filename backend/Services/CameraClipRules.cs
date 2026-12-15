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
    public const int MaxClipsPerAttempt = 400;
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

    /// <summary>Clips are accepted while the attempt runs and for <see cref="LateUploadWindow"/> after it was submitted.</summary>
    public static bool AcceptsClips(AttemptStatus status, DateTime? submittedAtUtc, DateTime nowUtc) =>
        status == AttemptStatus.InProgress
        || (submittedAtUtc is DateTime submitted && nowUtc <= submitted + LateUploadWindow);

    /// <summary>
    /// The time span a clip covers. The browser's start time is kept between the attempt start and now,
    /// and the end is never later than now, so a wrong device clock cannot move a clip outside the attempt.
    /// </summary>
    public static (DateTime FromUtc, DateTime ToUtc) RecordedSpan(
        DateTime startedAtUtc,
        int durationMs,
        DateTime attemptStartedAtUtc,
        DateTime nowUtc
    )
    {
        var fromUtc = startedAtUtc < attemptStartedAtUtc ? attemptStartedAtUtc : startedAtUtc;
        if (fromUtc > nowUtc)
        {
            fromUtc = nowUtc;
        }

        var toUtc = fromUtc.AddMilliseconds(durationMs);
        return (fromUtc, toUtc < nowUtc ? toUtc : nowUtc);
    }

    public static bool IsWithinAttemptLimits(int savedClipCount, long savedBytes, int newClipBytes) =>
        savedClipCount < MaxClipsPerAttempt && savedBytes + newClipBytes <= MaxBytesPerAttempt;
}
