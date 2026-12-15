namespace ExamSphere.Api.AiProctoring;

/// <summary>
/// Pure rules that turn an AI verdict into the details of an AiFlag activity event, with no I/O so they are easy
/// to unit test. A flag is a review signal for the examiner and never changes marks.
/// </summary>
public static class AiFlagRules
{
    /// <summary>The length of ExamActivityLog.Details.</summary>
    public const int MaxDetailsLength = 500;

    private const string Ellipsis = "...";
    private const string UnclearLabel = "image unclear";

    // What an examiner should look at, in the order it is listed.
    private static readonly (string Label, Func<SnapshotVerdict, bool> IsSeen)[] Flags =
    [
        ("phone visible", verdict => verdict.PhoneVisible),
        ("another person", verdict => verdict.OtherPerson),
        ("no person", verdict => verdict.NoPerson),
        ("looking away", verdict => verdict.LookingAway),
        ("notes or book", verdict => verdict.NotesOrBook),
        ("headphones", verdict => verdict.Headphones),
        ("another screen", verdict => verdict.OtherScreen),
    ];

    public static IReadOnlyList<string> FlagsOf(SnapshotVerdict verdict) =>
        [.. Flags.Where(flag => flag.IsSeen(verdict)).Select(flag => flag.Label)];

    /// <summary>
    /// Only a flag the AI is at least fairly sure of is recorded: a low-confidence guess would put noise in front
    /// of the examiner. An unclear frame on its own is not a flag (a dark room is not cheating).
    /// </summary>
    public static bool ShouldRecord(SnapshotVerdict verdict) =>
        verdict.Confidence is AiConfidence.Medium or AiConfidence.High && FlagsOf(verdict).Count > 0;

    /// <summary>
    /// E.g. "AI review (claude-opus-5-5, high confidence): phone visible, another person - A phone is on the desk."
    /// Whitespace in the model's summary is collapsed, and the text is cut to fit the details column.
    /// </summary>
    public static string Details(SnapshotVerdict verdict)
    {
        var labels = verdict.ImageUnclear ? FlagsOf(verdict).Append(UnclearLabel) : FlagsOf(verdict);
        var summary = string.Join(' ', verdict.Summary.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var details =
            $"AI review ({verdict.Model}, {ConfidenceText(verdict.Confidence)} confidence): {string.Join(", ", labels)}"
            + (summary.Length > 0 ? $" - {summary}" : "");
        if (details.Length <= MaxDetailsLength)
        {
            return details;
        }
        // Half of an emoji (a UTF-16 surrogate pair) is not valid text, and PostgreSQL would refuse the whole row.
        var cut = MaxDetailsLength - Ellipsis.Length;
        return details[..(char.IsHighSurrogate(details[cut - 1]) ? cut - 1 : cut)] + Ellipsis;
    }

    private static string ConfidenceText(AiConfidence confidence) =>
        confidence switch
        {
            AiConfidence.High => "high",
            AiConfidence.Medium => "medium",
            _ => "low",
        };
}
