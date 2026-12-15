using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

/// <summary>How urgently an examiner should look at an attempt's camera clips and activity log.</summary>
public enum ReviewPriority
{
    None,
    Low,
    Medium,
    High,
}

/// <summary>An attempt's review priority and the event types that raised it most, heaviest first.</summary>
public sealed record IntegrityAssessment(ReviewPriority Priority, IReadOnlyList<ActivityType> Reasons);

/// <summary>
/// Pure rules that rank an attempt for review from its activity event counts, so an examiner with many
/// students knows whose clips and logs to check first. A review aid only: it never changes marks and
/// proves nothing, because every signal can have an innocent cause (a calculator taken for a phone,
/// someone walking past the camera).
/// </summary>
public static class IntegrityReview
{
    // Points per event. A phone, a second person or a changed page rarely have an innocent cause, and an AI review
    // flag is recorded only when the AI is fairly sure of what it saw.
    public const int HeavyWeight = 5;
    public const int MediumWeight = 2;
    public const int LightWeight = 1;

    // Total points at which each priority starts: one heavy event is Medium, two are High.
    public const int LowFrom = 1;
    public const int MediumFrom = 5;
    public const int HighFrom = 10;

    public const int MaxReasons = 3;

    /// <summary>Points for one event of this type.</summary>
    public static int WeightOf(ActivityType type) =>
        type switch
        {
            ActivityType.PhoneDetected
            or ActivityType.MultipleFaces
            or ActivityType.PaperTampered
            or ActivityType.AiFlag => HeavyWeight,
            ActivityType.FaceMissing
            or ActivityType.TabHidden
            or ActivityType.FullscreenExit
            or ActivityType.CameraOff
            or ActivityType.FaceCheckOff
            or ActivityType.VoiceDetected
            or ActivityType.MicrophoneOff => MediumWeight,
            ActivityType.LookingAway
            or ActivityType.WindowBlur
            or ActivityType.Copy
            or ActivityType.Cut
            or ActivityType.Paste
            or ActivityType.ContextMenu => LightWeight,
            // A dropped connection is rarely the student's doing; the activity log still lists it.
            ActivityType.ConnectionLost => 0,
            // The examiner's own actions are not signals from the student's browser.
            ActivityType.ExaminerWarning or ActivityType.ExaminerEndedAttempt => 0,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown activity type."),
        };

    /// <summary>
    /// Adds up the points of every event and lists the <see cref="MaxReasons"/> event types that scored most.
    /// Equal scores list the heavier event type first.
    /// </summary>
    public static IntegrityAssessment Assess(IReadOnlyDictionary<ActivityType, int> eventCounts)
    {
        var scored = eventCounts.Select(Score).Where(item => item.Points > 0).ToList();
        var reasons = scored
            .OrderByDescending(item => item.Points)
            .ThenByDescending(item => item.Weight)
            .ThenBy(item => item.Type)
            .Take(MaxReasons)
            .Select(item => item.Type)
            .ToList();
        return new IntegrityAssessment(PriorityFor(scored.Sum(item => item.Points)), reasons);
    }

    private static (ActivityType Type, int Weight, int Points) Score(KeyValuePair<ActivityType, int> count)
    {
        var weight = WeightOf(count.Key);
        return (count.Key, weight, weight * count.Value);
    }

    private static ReviewPriority PriorityFor(int points) =>
        points switch
        {
            >= HighFrom => ReviewPriority.High,
            >= MediumFrom => ReviewPriority.Medium,
            >= LowFrom => ReviewPriority.Low,
            _ => ReviewPriority.None,
        };
}
