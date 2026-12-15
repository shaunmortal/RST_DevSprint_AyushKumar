using System.Globalization;

using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class ExamScheduleTests
{
    private static readonly DateTime Start = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime End = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(-1, ExamStatus.Upcoming)]
    [InlineData(0, ExamStatus.Active)] // available exactly at the scheduled start
    [InlineData(119, ExamStatus.Active)]
    [InlineData(120, ExamStatus.Completed)] // closed exactly at the scheduled end
    public void StatusAt_FollowsTheScheduledWindow(int minutesAfterStart, ExamStatus expected)
    {
        var now = Start.AddMinutes(minutesAfterStart);

        Assert.Equal(expected, ExamSchedule.StatusAt(Start, End, now));
    }

    [Fact]
    public void Deadline_IsStartPlusDuration_WhenThatIsBeforeTheExamEnd()
    {
        var attemptStart = Start.AddMinutes(10);

        var deadline = ExamSchedule.AttemptDeadline(attemptStart, End, durationMinutes: 30);

        Assert.Equal(Start.AddMinutes(40), deadline);
    }

    [Fact]
    public void Deadline_IsCutToTheExamEnd_WhenTheStudentStartsLate()
    {
        // Starts 20 minutes before the end with a 30-minute duration: only 20 minutes are allowed.
        var attemptStart = End.AddMinutes(-20);

        var deadline = ExamSchedule.AttemptDeadline(attemptStart, End, durationMinutes: 30);

        Assert.Equal(End, deadline);
    }

    [Fact]
    public void Deadline_IsTheExamEnd_WhenThereIsNoDuration()
    {
        var deadline = ExamSchedule.AttemptDeadline(Start.AddMinutes(5), End, durationMinutes: null);

        Assert.Equal(End, deadline);
    }

    // The owner's example: an exam open from 10:00 to 11:00.
    private static readonly DateTime TenAm = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ElevenAm = TenAm.AddHours(1);

    private static DateTime At(string time) => TenAm.Date + TimeSpan.Parse(time, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("09:59:59", ExamStatus.Upcoming)] // too early: the exam cannot be started
    [InlineData("10:00:00", ExamStatus.Active)]
    [InlineData("10:59:59", ExamStatus.Active)]
    [InlineData("11:00:00", ExamStatus.Completed)] // too late: the exam cannot be started
    [InlineData("11:30:00", ExamStatus.Completed)]
    public void TenToEleven_CanBeStartedOnlyInsideTheWindow(string now, ExamStatus expected)
    {
        Assert.Equal(expected, ExamSchedule.StatusAt(TenAm, ElevenAm, At(now)));
    }

    [Theory]
    [InlineData("10:00", null, "11:00")] // no duration: until the end time
    [InlineData("10:30", null, "11:00")] // joined late: still ends at 11:00
    [InlineData("10:30", 60, "11:00")] // a 60-minute duration gives no time past 11:00
    [InlineData("10:00", 30, "10:30")] // the duration counts from the student's own start
    [InlineData("10:50", 30, "11:00")] // 10 minutes left, not 30
    public void TenToEleven_NobodyGetsTimePastTheEnd(string joinedAt, int? durationMinutes, string expectedDeadline)
    {
        var deadline = ExamSchedule.AttemptDeadline(At(joinedAt), ElevenAm, durationMinutes);

        Assert.Equal(At(expectedDeadline), deadline);
        Assert.True(deadline <= ElevenAm);
    }
}
