using ExamSphere.Api.AiProctoring;

namespace ExamSphere.Api.Tests;

public class AiFlagRulesTests
{
    private static readonly SnapshotVerdict Clear = new(
        PhoneVisible: false,
        OtherPerson: false,
        NoPerson: false,
        LookingAway: false,
        NotesOrBook: false,
        Headphones: false,
        OtherScreen: false,
        ImageUnclear: false,
        Confidence: AiConfidence.High,
        Summary: "The student looks at the screen."
    )
    {
        Model = "claude-opus-5-5",
    };

    [Fact]
    public void FlagsOf_ListsEverythingSeen_InAFixedOrder()
    {
        var verdict = Clear with
        {
            PhoneVisible = true,
            OtherPerson = true,
            NoPerson = true,
            LookingAway = true,
            NotesOrBook = true,
            Headphones = true,
            OtherScreen = true,
        };

        var flags = AiFlagRules.FlagsOf(verdict);

        Assert.Equal(
            [
                "phone visible",
                "another person",
                "no person",
                "looking away",
                "notes or book",
                "headphones",
                "another screen",
            ],
            flags
        );
    }

    [Fact]
    public void FlagsOf_IsEmpty_ForAClearVerdict()
    {
        Assert.Empty(AiFlagRules.FlagsOf(Clear));
    }

    [Theory]
    [InlineData(AiConfidence.Medium)]
    [InlineData(AiConfidence.High)]
    public void ShouldRecord_IsTrue_ForAFlagWithMediumOrHighConfidence(AiConfidence confidence)
    {
        Assert.True(AiFlagRules.ShouldRecord(Clear with { PhoneVisible = true, Confidence = confidence }));
    }

    [Fact]
    public void ShouldRecord_IgnoresLowConfidenceFlags()
    {
        Assert.False(AiFlagRules.ShouldRecord(Clear with { PhoneVisible = true, Confidence = AiConfidence.Low }));
    }

    [Fact]
    public void ShouldRecord_IgnoresAVerdictWithoutFlags()
    {
        Assert.False(AiFlagRules.ShouldRecord(Clear));
    }

    [Fact]
    public void ShouldRecord_IgnoresAnUnclearImageOnItsOwn()
    {
        Assert.False(AiFlagRules.ShouldRecord(Clear with { ImageUnclear = true }));
    }

    [Fact]
    public void Details_NamesModelConfidenceFlagsAndSummary()
    {
        var verdict = Clear with
        {
            PhoneVisible = true,
            OtherPerson = true,
            Summary = "A phone is on the desk and a second person stands behind.",
        };

        var details = AiFlagRules.Details(verdict);

        Assert.Equal(
            "AI review (claude-opus-5-5, high confidence): phone visible, another person"
                + " - A phone is on the desk and a second person stands behind.",
            details
        );
    }

    [Fact]
    public void Details_AddsImageUnclear_AfterTheFlags()
    {
        var verdict = Clear with
        {
            LookingAway = true,
            ImageUnclear = true,
            Confidence = AiConfidence.Medium,
            Summary = "",
        };

        Assert.Equal(
            "AI review (claude-opus-5-5, medium confidence): looking away, image unclear",
            AiFlagRules.Details(verdict)
        );
    }

    [Fact]
    public void Details_CollapsesWhitespaceInTheSummary()
    {
        var verdict = Clear with { NotesOrBook = true, Summary = "  Notes\n on the\tdesk.  " };

        Assert.EndsWith(" - Notes on the desk.", AiFlagRules.Details(verdict));
    }

    [Fact]
    public void Details_IsCutToTheDetailsColumn_WithAnEllipsis()
    {
        var verdict = Clear with { PhoneVisible = true, Summary = new string('x', 1000) };

        var details = AiFlagRules.Details(verdict);

        Assert.Equal(AiFlagRules.MaxDetailsLength, details.Length);
        Assert.EndsWith("...", details);
    }

    [Fact]
    public void Details_NeverCutsAnEmojiInHalf()
    {
        var flagged = Clear with { PhoneVisible = true };
        var prefixLength = AiFlagRules.Details(flagged with { Summary = "" }).Length + " - ".Length;
        // The emoji's first UTF-16 half falls on the last character that fits before the ellipsis.
        var fitting = AiFlagRules.MaxDetailsLength - "...".Length - 1 - prefixLength;
        var verdict = flagged with { Summary = new string('x', fitting) + "😀" + new string('x', 100) };

        var details = AiFlagRules.Details(verdict);

        // Half an emoji is not valid text: PostgreSQL would refuse the row and the flag would be lost.
        Assert.EndsWith("x...", details);
        Assert.True(details.Length <= AiFlagRules.MaxDetailsLength);
    }
}
