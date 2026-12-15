using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class CameraClipRulesTests
{
    // An attempt started at 10:00; the server clock says it is now 10:20.
    private static readonly DateTime AttemptStart = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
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

        var (from, to) = CameraClipRules.RecordedSpan(startedAt, durationMs: 30_000, AttemptStart, Now);

        Assert.Equal(startedAt, from);
        Assert.Equal(startedAt.AddSeconds(30), to);
    }

    [Fact]
    public void RecordedSpan_MovesTheStartToTheAttemptStart_WhenTheDeviceClockIsBehind()
    {
        var (from, to) = CameraClipRules.RecordedSpan(
            AttemptStart.AddHours(-3),
            durationMs: 30_000,
            AttemptStart,
            Now
        );

        Assert.Equal(AttemptStart, from);
        Assert.Equal(AttemptStart.AddSeconds(30), to);
    }

    [Fact]
    public void RecordedSpan_IsCutToNow_WhenTheDeviceClockIsAhead()
    {
        var (from, to) = CameraClipRules.RecordedSpan(Now.AddHours(2), durationMs: 30_000, AttemptStart, Now);

        Assert.Equal(Now, from);
        Assert.Equal(Now, to);
    }

    [Fact]
    public void RecordedSpan_NeverEndsAfterNow()
    {
        // Started 10 seconds ago but claims to be 2 minutes long.
        var startedAt = Now.AddSeconds(-10);

        var (from, to) = CameraClipRules.RecordedSpan(startedAt, CameraClipRules.MaxDurationMs, AttemptStart, Now);

        Assert.Equal(startedAt, from);
        Assert.Equal(Now, to);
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
    [InlineData(0, 0, 1, true)]
    [InlineData(CameraClipRules.MaxClipsPerAttempt - 1, 0, 1, true)] // the 400th clip is accepted
    [InlineData(CameraClipRules.MaxClipsPerAttempt, 0, 1, false)] // the 401st is not
    [InlineData(10, CameraClipRules.MaxBytesPerAttempt - 100, 100, true)] // exactly 400 MB in total
    [InlineData(10, CameraClipRules.MaxBytesPerAttempt - 100, 101, false)]
    public void IsWithinAttemptLimits_CapsTheClipCountAndTotalSize(
        int savedClipCount,
        long savedBytes,
        int newClipBytes,
        bool expected
    )
    {
        Assert.Equal(expected, CameraClipRules.IsWithinAttemptLimits(savedClipCount, savedBytes, newClipBytes));
    }
}
