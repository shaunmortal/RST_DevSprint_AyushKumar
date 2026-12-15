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
}
