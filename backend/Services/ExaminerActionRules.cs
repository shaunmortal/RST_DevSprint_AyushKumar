using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

/// <summary>
/// Pure rules for the examiner's actions on a running attempt (a warning, ending the exam early), with no
/// database access so they are easy to unit test.
/// </summary>
public static class ExaminerActionRules
{
    /// <summary>Longest warning or reason; it is stored in <see cref="ExamActivityLog.WarningShown"/>.</summary>
    public const int MaxTextLength = 300;

    private const string EndedText = "Your examiner ended this exam.";

    /// <summary>
    /// The examiner's text as stored and shown to the student: trimmed, 1 to <see cref="MaxTextLength"/> characters,
    /// and free of control characters other than line breaks and tabs (PostgreSQL text cannot even store a NUL).
    /// Null when the text does not qualify.
    /// </summary>
    public static string? CleanText(string? text)
    {
        var trimmed = text?.Trim();
        return trimmed is { Length: > 0 and <= MaxTextLength } && !trimmed.Any(IsForbiddenControl) ? trimmed : null;
    }

    /// <summary>
    /// An examiner can act only on an attempt still running: in progress and before its deadline. After the deadline
    /// the auto-submit finalizes it within seconds anyway.
    /// </summary>
    public static bool IsRunning(AttemptStatus status, DateTime deadlineUtc, DateTime nowUtc) =>
        status == AttemptStatus.InProgress && nowUtc < deadlineUtc;

    public static bool IsExaminerAction(ActivityType type) =>
        type is ActivityType.ExaminerWarning or ActivityType.ExaminerEndedAttempt;

    /// <summary>
    /// What a student's browser may report: any browser event, never an examiner action or an AI review flag, which
    /// only the server records so a student cannot forge one. Undefined numbers are refused earlier, by the
    /// validation of <see cref="Dtos.ActivityRequest"/>.
    /// </summary>
    public static bool StudentCanReport(ActivityType type) => !IsExaminerAction(type) && type != ActivityType.AiFlag;

    /// <summary>What the student is told after the examiner ended the exam, with the reason when it is known.</summary>
    public static string EndedMessage(string? reason) =>
        string.IsNullOrWhiteSpace(reason) ? EndedText : $"{EndedText} Reason: {reason}";

    private static bool IsForbiddenControl(char character) =>
        char.IsControl(character) && character is not ('\n' or '\r' or '\t');
}
