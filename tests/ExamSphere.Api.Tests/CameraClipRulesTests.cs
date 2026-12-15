using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class CameraClipRulesTests
{
    // An attempt from 10:00 to its 11:00 deadline; the server clock says it is now 10:20.
    private static readonly DateTime AttemptStart = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Deadline = AttemptStart.AddHours(1);
    private static readonly DateTime Now = AttemptStart.AddMinutes(20);

    [Theory]
    [InlineData("video/webm")]
    [InlineData("video/mp4")]
    [InlineData("VIDEO/WEBM")] // media types are case-insensitive
    [InlineData("Video/Mp4")]
    [InlineData("video/webm;codecs=vp8")] // what MediaRecorder reports
    [InlineData("video/webm; codecs=\"vp8, opus\"")]
    [InlineData("video/mp4;codecs=avc1.42E01E")]
    public void IsAllowedContentType_AcceptsWebmAndMp4_WithParametersInAnyCase(string contentType)
    {
        Assert.True(CameraClipRules.IsAllowedContentType(contentType));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("text/plain")]
    [InlineData("application/octet-stream")]
    [InlineData("video/ogg")]
    [InlineData("video/*")]
    [InlineData("video/webmx")]
    [InlineData("video/webm codecs")]
    [InlineData("video/webm;codecs=vp8,opus")] // an unquoted list is not a valid header to send back on playback
    public void IsAllowedContentType_RejectsOtherOrMalformedTypes(string? contentType)
    {
        Assert.False(CameraClipRules.IsAllowedContentType(contentType));
    }

    [Theory]
    [InlineData("video/webm;codecs=vp8,opus", "video/webm;codecs=\"vp8,opus\"")] // MediaRecorder with sound
    [InlineData("video/webm;codecs=VP8,Opus", "video/webm;codecs=\"VP8,Opus\"")]
    [InlineData("video/webm;codecs=vp8", "video/webm;codecs=vp8")] // valid headers are stored unchanged
    [InlineData("video/webm;codecs=\"vp8,opus\"", "video/webm;codecs=\"vp8,opus\"")]
    [InlineData("video/mp4", "video/mp4")]
    public void NormalizeContentType_QuotesAnUnquotedCodecsList_SoItCanBeSentBack(string contentType, string expected)
    {
        Assert.Equal(expected, CameraClipRules.NormalizeContentType(contentType));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("text/plain")]
    [InlineData("video/ogg;codecs=theora,vorbis")]
    [InlineData("video/webm;codecs=\"vp8,opus")]
    [InlineData("video/webm;codecs=vp8,opus;x=1")]
    public void NormalizeContentType_RejectsOtherOrMalformedTypes(string? contentType)
    {
        Assert.Null(CameraClipRules.NormalizeContentType(contentType));
    }

    [Theory]
    [InlineData(CameraClipRules.MaxContentTypeLength - 2, true)]
    [InlineData(CameraClipRules.MaxContentTypeLength - 1, false)] // the quotes would not fit the database column
    public void NormalizeContentType_KeepsTheQuotedValueWithinTheColumn(int length, bool expected)
    {
        const string prefix = "video/webm;codecs=";
        var contentType = prefix + new string('a', length - prefix.Length - 2) + ",b";

        Assert.Equal(expected, CameraClipRules.NormalizeContentType(contentType) is not null);
    }

    [Theory]
    [InlineData(CameraClipRules.MaxContentTypeLength, true)]
    [InlineData(CameraClipRules.MaxContentTypeLength + 1, false)] // would not fit the database column
    public void IsAllowedContentType_LimitsTheLength(int length, bool expected)
    {
        const string prefix = "video/webm;x=";
        var contentType = prefix + new string('a', length - prefix.Length);

        Assert.Equal(expected, CameraClipRules.IsAllowedContentType(contentType));
    }

    [Fact]
    public void RecordedSpan_KeepsTheBrowserTimes_WhenTheyFitTheAttempt()
    {
        var startedAt = AttemptStart.AddMinutes(5);

        var (from, to) = CameraClipRules.RecordedSpan(startedAt, durationMs: 30_000, AttemptStart, Deadline, Now);

        Assert.Equal(startedAt, from);
        Assert.Equal(startedAt.AddSeconds(30), to);
    }

    [Fact]
    public void RecordedSpan_MovesTheStartToTheAttemptStart_WhenTheDeviceClockIsSlow()
    {
        var (from, to) = CameraClipRules.RecordedSpan(
            AttemptStart.AddHours(-3),
            durationMs: 30_000,
            AttemptStart,
            Deadline,
            Now
        );

        Assert.Equal(AttemptStart, from);
        Assert.Equal(AttemptStart.AddSeconds(30), to);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(2 * 60 * 60)]
    public void RecordedSpan_EndsNow_WhenTheDeviceClockIsFast(int secondsFast)
    {
        // A 30-second clip that ended just now, with a start time from a device clock that is ahead.
        var startedAt = Now.AddSeconds(secondsFast - 30);

        var (from, to) = CameraClipRules.RecordedSpan(startedAt, durationMs: 30_000, AttemptStart, Deadline, Now);

        Assert.Equal(Now.AddSeconds(-30), from);
        Assert.Equal(Now, to);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(120)]
    public void RecordedSpan_EndsAtTheAttemptEnd_WhenTheClipArrivesAfterIt(int secondsFast)
    {
        // Submitted at the 11:00 deadline while the student was offline. The clip recorded 10:59:30-11:00:00
        // is uploaded at 11:03, with a start time from a device clock that may be ahead.
        var startedAt = Deadline.AddSeconds(secondsFast - 30);

        var (from, to) = CameraClipRules.RecordedSpan(
            startedAt,
            durationMs: 30_000,
            AttemptStart,
            attemptEndUtc: Deadline,
            nowUtc: Deadline.AddMinutes(3)
        );

        Assert.Equal(Deadline.AddSeconds(-30), from);
        Assert.Equal(Deadline, to);
    }

    [Fact]
    public void RecordedSpan_StaysInsideTheAttempt_WhenTheClipIsLongerThanTheAttemptSoFar()
    {
        // 10 seconds into the attempt, a clip claims to be 2 minutes long.
        var now = AttemptStart.AddSeconds(10);

        var (from, to) = CameraClipRules.RecordedSpan(
            now.AddMinutes(-2),
            CameraClipRules.MaxDurationMs,
            AttemptStart,
            Deadline,
            now
        );

        Assert.Equal(AttemptStart, from);
        Assert.Equal(now, to);
    }

    [Theory]
    [InlineData(AttemptStatus.InProgress, null, true)]
    [InlineData(AttemptStatus.Submitted, 9, true)] // a clip queued while offline arrives late
    [InlineData(AttemptStatus.AutoSubmitted, 10, true)] // still accepted exactly at the end of the window
    [InlineData(AttemptStatus.Submitted, 11, false)]
    [InlineData(AttemptStatus.AutoSubmitted, 60, false)]
    public void AcceptsClips_DuringTheAttemptAndTenMinutesAfterTheSubmit(
        AttemptStatus status,
        int? minutesSinceSubmit,
        bool expected
    )
    {
        DateTime? submittedAt = minutesSinceSubmit is int minutes ? Now.AddMinutes(-minutes) : null;

        Assert.Equal(expected, CameraClipRules.AcceptsClips(status, submittedAt, Now));
    }

    [Theory]
    [InlineData(60, 0, 0, 1, true)]
    [InlineData(60, 279, 0, 1, true)] // 4 a minute plus 40: the 280th clip of a 60-minute attempt is accepted
    [InlineData(60, 280, 0, 1, false)] // the 281st is not
    [InlineData(240, 400, 0, 1, true)] // a 4-hour exam keeps recording past 400 clips
    [InlineData(60, 10, CameraClipRules.MaxBytesPerAttempt - 100, 100, true)] // exactly 400 MB in total
    [InlineData(60, 10, CameraClipRules.MaxBytesPerAttempt - 100, 101, false)]
    public void IsWithinAttemptLimits_CapsTheClipCountByThePlannedLengthAndTheTotalSize(
        int plannedMinutes,
        int savedClipCount,
        long savedBytes,
        int newClipBytes,
        bool expected
    )
    {
        var plannedLength = TimeSpan.FromMinutes(plannedMinutes);

        Assert.Equal(
            expected,
            CameraClipRules.IsWithinAttemptLimits(plannedLength, savedClipCount, savedBytes, newClipBytes)
        );
    }
}
