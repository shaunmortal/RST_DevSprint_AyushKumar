using System.Globalization;
using System.Text;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Csv;

namespace ExamSphere.Api.Tests;

public class CsvExportsTests
{
    private static readonly DateTime Started = new(2026, 12, 15, 6, 35, 33, 758, DateTimeKind.Utc);

    private static readonly ResultDto Result = new(
        AttemptId: 1,
        ExamId: 1,
        ExamTitle: "C# and Web Basics Quiz",
        StudentId: 3,
        StudentName: "Rahul Verma",
        StudentEmail: "student1@examsphere.test",
        Status: AttemptStatus.AutoSubmitted,
        StartedAtUtc: Started,
        SubmittedAtUtc: Started.AddMinutes(30),
        TotalMarks: 15,
        PassingMarks: 6,
        ObtainedMarks: 2,
        Percentage: 13.33m,
        IsPassed: false,
        CorrectCount: 1,
        WrongCount: 1,
        UnansweredCount: 4
    );

    [Fact]
    public void Results_WritesTheHeaderAndOneRowPerAttempt()
    {
        var lines = Lines(CsvExports.Results([Result, Result with { StudentName = "Ananya Gupta", IsPassed = true }]));

        Assert.Equal(
            "Student,Email,Status,Started (UTC),Submitted (UTC),Obtained marks,Total marks,Percentage,Result,"
                + "Correct,Wrong,Unanswered",
            lines[0]
        );
        Assert.Equal(
            "Rahul Verma,student1@examsphere.test,AutoSubmitted,2026-12-15T06:35:33Z,2026-12-15T07:05:33Z,"
                + "2,15,13.33,Fail,1,1,4",
            lines[1]
        );
        Assert.StartsWith("Ananya Gupta,", lines[2]);
        Assert.Contains(",Pass,", lines[2]);
    }

    [Fact]
    public void Results_FormatsNumbersTheSameInEveryCulture()
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            var lines = Lines(CsvExports.Results([Result with { Percentage = 66.5m }]));

            Assert.Contains(",66.50,", lines[1]);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void ActivityLogs_LeavesMissingValuesEmptyAndNeutralisesFormulas()
    {
        var log = new ActivityLogDto(
            Id: 7,
            AttemptId: 2,
            ExamId: 1,
            ExamTitle: "C# and Web Basics Quiz",
            StudentId: 3,
            StudentName: "Rahul Verma",
            StudentEmail: "student1@examsphere.test",
            EventType: ActivityType.Paste,
            Details: "=HYPERLINK(\"http://example.com\")",
            WarningShown: null,
            DurationSeconds: null,
            RecordedAtUtc: Started,
            ClientTimeUtc: null,
            ExaminerName: null
        );

        var lines = Lines(CsvExports.ActivityLogs([log]));

        Assert.Equal(
            "Recorded (UTC),Exam,Student,Email,Event,Details,Warning shown,Away (seconds),Device time (UTC),Examiner",
            lines[0]
        );
        Assert.Equal(
            "2026-12-15T06:35:33Z,C# and Web Basics Quiz,Rahul Verma,student1@examsphere.test,Paste,"
                + "\"'=HYPERLINK(\"\"http://example.com\"\")\",,,,",
            lines[1]
        );
    }

    /// <summary>The lines of an export, without the byte order mark and the final line break.</summary>
    private static string[] Lines(byte[] csv) => Encoding.UTF8.GetString(csv[3..]).TrimEnd().Split("\r\n");
}
