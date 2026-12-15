namespace ExamSphere.Api.Services;

public enum ExamStatus
{
    Upcoming,
    Active,
    Completed,
}

/// <summary>
/// Pure scheduling rules with no database access, so they are easy to unit test.
/// All times are UTC and always come from the server clock, never from the student's device.
/// </summary>
public static class ExamSchedule
{
    public static ExamStatus StatusAt(DateTime startUtc, DateTime endUtc, DateTime nowUtc) =>
        nowUtc < startUtc ? ExamStatus.Upcoming
        : nowUtc < endUtc ? ExamStatus.Active
        : ExamStatus.Completed;

    /// <summary>An attempt ends at the earlier of (attempt start + duration) and the exam's scheduled end.</summary>
    public static DateTime AttemptDeadline(DateTime attemptStartUtc, DateTime examEndUtc, int? durationMinutes)
    {
        if (durationMinutes is null)
        {
            return examEndUtc;
        }

        var byDuration = attemptStartUtc.AddMinutes(durationMinutes.Value);
        return byDuration < examEndUtc ? byDuration : examEndUtc;
    }
}
