using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class IntegrityReviewTests
{
    /// <summary>Counts for every event type, zeros included, exactly as the live monitor passes them.</summary>
    private static Dictionary<ActivityType, int> Counts(params (ActivityType Type, int Count)[] counts) =>
        MonitoringService.CountByType(counts);

    [Fact]
    public void Assess_GivesNoPriority_WhenNothingWasRecorded()
    {
        var counts = Counts();

        var review = IntegrityReview.Assess(counts);

        Assert.Equal(ReviewPriority.None, review.Priority);
        Assert.Empty(review.Reasons);
    }

    [Fact]
    public void Assess_IgnoresLostConnections()
    {
        var counts = Counts((ActivityType.ConnectionLost, 20));

        var review = IntegrityReview.Assess(counts);

        Assert.Equal(ReviewPriority.None, review.Priority);
        Assert.Empty(review.Reasons);
    }

    [Fact]
    public void Assess_IgnoresTheExaminersWarningsAndEnd()
    {
        var counts = Counts((ActivityType.ExaminerWarning, 5), (ActivityType.ExaminerEndedAttempt, 1));

        var review = IntegrityReview.Assess(counts);

        Assert.Equal(ReviewPriority.None, review.Priority);
        Assert.Empty(review.Reasons);
    }

    [Theory]
    [InlineData(ActivityType.PhoneDetected)]
    [InlineData(ActivityType.MultipleFaces)]
    [InlineData(ActivityType.PaperTampered)]
    public void Assess_GivesMedium_ForOneHeavyEvent(ActivityType heavy)
    {
        var counts = Counts((heavy, 1));

        var review = IntegrityReview.Assess(counts);

        Assert.Equal(ReviewPriority.Medium, review.Priority);
        Assert.Equal([heavy], review.Reasons);
    }

    [Fact]
    public void Assess_GivesHigh_ForAPhoneAndASecondPerson()
    {
        var counts = Counts((ActivityType.PhoneDetected, 1), (ActivityType.MultipleFaces, 1));

        var review = IntegrityReview.Assess(counts);

        Assert.Equal(ReviewPriority.High, review.Priority);
    }

    [Theory]
    [InlineData(0, ReviewPriority.None)]
    [InlineData(IntegrityReview.LowFrom, ReviewPriority.Low)]
    [InlineData(IntegrityReview.MediumFrom - 1, ReviewPriority.Low)]
    [InlineData(IntegrityReview.MediumFrom, ReviewPriority.Medium)]
    [InlineData(IntegrityReview.HighFrom - 1, ReviewPriority.Medium)]
    [InlineData(IntegrityReview.HighFrom, ReviewPriority.High)]
    public void Assess_StartsEachPriorityAtItsThreshold(int lookingAwayCount, ReviewPriority expected)
    {
        // Looking away is a light event: one point each.
        var counts = Counts((ActivityType.LookingAway, lookingAwayCount));

        var review = IntegrityReview.Assess(counts);

        Assert.Equal(expected, review.Priority);
    }

    [Fact]
    public void Assess_ListsTheEventTypesThatScoredMost_UpToThree()
    {
        // 3 tab switches = 6 points, 1 phone = 5, 2 looking away = 2, 1 copy = 1.
        var counts = Counts(
            (ActivityType.TabHidden, 3),
            (ActivityType.PhoneDetected, 1),
            (ActivityType.LookingAway, 2),
            (ActivityType.Copy, 1)
        );

        var review = IntegrityReview.Assess(counts);

        Assert.Equal(ReviewPriority.High, review.Priority);
        Assert.Equal([ActivityType.TabHidden, ActivityType.PhoneDetected, ActivityType.LookingAway], review.Reasons);
    }

    [Fact]
    public void Assess_ListsTheHeavierEventTypeFirst_WhenTheyScoreTheSame()
    {
        // 5 looking away and 1 phone both score 5 points.
        var counts = Counts((ActivityType.LookingAway, 5), (ActivityType.PhoneDetected, 1));

        var review = IntegrityReview.Assess(counts);

        Assert.Equal([ActivityType.PhoneDetected, ActivityType.LookingAway], review.Reasons);
    }

    [Theory]
    [InlineData(ActivityType.VoiceDetected)]
    [InlineData(ActivityType.MicrophoneOff)]
    public void WeightOf_CountsVoiceAndMicrophoneEventsAsMedium(ActivityType type)
    {
        var weight = IntegrityReview.WeightOf(type);

        Assert.Equal(IntegrityReview.MediumWeight, weight);
    }

    [Fact]
    public void WeightOf_CoversEveryActivityType()
    {
        var types = Enum.GetValues<ActivityType>();

        var weights = types.Select(IntegrityReview.WeightOf).ToList();

        Assert.All(weights, weight => Assert.InRange(weight, 0, IntegrityReview.HeavyWeight));
    }
}
