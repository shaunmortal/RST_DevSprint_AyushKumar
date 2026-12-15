using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class ExaminerActionRulesTests
{
    private static readonly DateTime Deadline = new(2026, 12, 15, 11, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("Please keep your eyes on your own screen.", "Please keep your eyes on your own screen.")]
    [InlineData("  Phone seen on camera.  \n", "Phone seen on camera.")]
    [InlineData("Line one\nLine two\r\n\tindented", "Line one\nLine two\r\n\tindented")]
    public void CleanText_TrimsAndKeepsLineBreaksAndTabs(string text, string expected)
    {
        Assert.Equal(expected, ExaminerActionRules.CleanText(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n\t ")]
    [InlineData("Stop\0now")] // PostgreSQL text cannot store a NUL
    [InlineData("Bell \u0007")]
    [InlineData("\u001b[31mred")]
    public void CleanText_RejectsEmptyTextAndControlCharacters(string? text)
    {
        Assert.Null(ExaminerActionRules.CleanText(text));
    }

    [Theory]
    [InlineData(ExaminerActionRules.MaxTextLength, true)]
    [InlineData(ExaminerActionRules.MaxTextLength + 1, false)] // would not fit the WarningShown column
    public void CleanText_LimitsTheLength(int length, bool accepted)
    {
        var text = new string('a', length);

        Assert.Equal(accepted, ExaminerActionRules.CleanText(text) is not null);
    }

    [Fact]
    public void CleanText_MeasuresTheLengthAfterTrimming()
    {
        var text = $"  {new string('a', ExaminerActionRules.MaxTextLength)}  ";

        Assert.Equal(ExaminerActionRules.MaxTextLength, ExaminerActionRules.CleanText(text)?.Length);
    }

    [Theory]
    [InlineData(AttemptStatus.InProgress, -1, true)]
    [InlineData(AttemptStatus.InProgress, 0, false)] // at the deadline the auto-submit takes over
    [InlineData(AttemptStatus.InProgress, 5, false)]
    [InlineData(AttemptStatus.Submitted, -1, false)]
    [InlineData(AttemptStatus.AutoSubmitted, -1, false)]
    [InlineData(AttemptStatus.EndedByExaminer, -1, false)]
    public void IsRunning_OnlyBeforeTheDeadlineOfAnAttemptInProgress(
        AttemptStatus status,
        int secondsFromDeadline,
        bool expected
    )
    {
        var now = Deadline.AddSeconds(secondsFromDeadline);

        Assert.Equal(expected, ExaminerActionRules.IsRunning(status, Deadline, now));
    }

    [Theory]
    [InlineData(ActivityType.TabHidden, true)]
    [InlineData(ActivityType.Paste, true)]
    [InlineData(ActivityType.PaperTampered, true)]
    [InlineData(ActivityType.ExaminerWarning, false)] // only the server records the examiner's actions
    [InlineData(ActivityType.ExaminerEndedAttempt, false)]
    [InlineData((ActivityType)999, false)] // a number that is not an event type
    public void StudentCanReport_OnlyDefinedBrowserEvents(ActivityType type, bool expected)
    {
        Assert.Equal(expected, ExaminerActionRules.StudentCanReport(type));
    }

    [Theory]
    [InlineData("Phone seen on camera.", "Your examiner ended this exam. Reason: Phone seen on camera.")]
    [InlineData(null, "Your examiner ended this exam.")]
    public void EndedMessage_IncludesTheReasonWhenKnown(string? reason, string expected)
    {
        Assert.Equal(expected, ExaminerActionRules.EndedMessage(reason));
    }
}
