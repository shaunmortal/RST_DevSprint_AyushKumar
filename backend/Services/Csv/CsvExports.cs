using System.Globalization;

using ExamSphere.Api.Dtos;

namespace ExamSphere.Api.Services.Csv;

/// <summary>
/// Column layouts of the staff CSV exports. Times are UTC in ISO 8601 and numbers use the invariant culture,
/// so a file reads the same whatever the server's language settings are.
/// </summary>
public static class CsvExports
{
    private static readonly string[] ResultColumns =
    [
        "Student",
        "Email",
        "Status",
        "Started (UTC)",
        "Submitted (UTC)",
        "Obtained marks",
        "Total marks",
        "Percentage",
        "Result",
        "Correct",
        "Wrong",
        "Unanswered",
    ];

    private static readonly string[] ActivityColumns =
    [
        "Recorded (UTC)",
        "Exam",
        "Student",
        "Email",
        "Event",
        "Details",
        "Warning shown",
        "Away (seconds)",
        "Device time (UTC)",
        "Examiner",
    ];

    /// <summary>One row per submitted attempt, as returned by <see cref="ResultService.ForStaffAsync"/>.</summary>
    public static byte[] Results(IEnumerable<ResultDto> results) =>
        CsvWriter.Write(
            ResultColumns,
            results.Select(result => new string?[]
            {
                result.StudentName,
                result.StudentEmail,
                result.Status.ToString(),
                Utc(result.StartedAtUtc),
                Utc(result.SubmittedAtUtc),
                Number(result.ObtainedMarks),
                Number(result.TotalMarks),
                result.Percentage.ToString("0.00", CultureInfo.InvariantCulture),
                result.IsPassed ? "Pass" : "Fail",
                Number(result.CorrectCount),
                Number(result.WrongCount),
                Number(result.UnansweredCount),
            })
        );

    /// <summary>
    /// One row per activity log entry (browser event or examiner action), as returned by
    /// <see cref="MonitoringService.LogsAsync"/>.
    /// </summary>
    public static byte[] ActivityLogs(IEnumerable<ActivityLogDto> logs) =>
        CsvWriter.Write(
            ActivityColumns,
            logs.Select(log => new string?[]
            {
                Utc(log.RecordedAtUtc),
                log.ExamTitle,
                log.StudentName,
                log.StudentEmail,
                log.EventType.ToString(),
                log.Details,
                log.WarningShown,
                log.DurationSeconds?.ToString(CultureInfo.InvariantCulture),
                Utc(log.ClientTimeUtc),
                log.ExaminerName,
            })
        );

    private static string? Utc(DateTime? value) =>
        value?.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
