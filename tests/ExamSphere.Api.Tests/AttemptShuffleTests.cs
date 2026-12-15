using ExamSphere.Api.Dtos;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class AttemptShuffleTests
{
    // Ten question ids, and the four options of one question as a student sees them.
    private static readonly int[] QuestionIds = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
    private static readonly AttemptOptionDto[] Options =
    [
        new(101, "static"),
        new(102, "sealed"),
        new(103, "abstract"),
        new(104, "readonly"),
    ];

    [Theory]
    [InlineData(42L, new[] { 1, 10, 6, 9, 7, 5, 8, 3, 2, 4 })]
    [InlineData(-1L, new[] { 4, 5, 3, 8, 6, 1, 9, 2, 10, 7 })] // half of all random seeds are negative
    public void Questions_FollowAFixedOrderForASeed(long seed, int[] expected)
    {
        // Pinned values: changing the algorithm would reorder the papers of students in the middle of an exam.
        Assert.Equal(expected, AttemptShuffle.Questions(QuestionIds, seed));
    }

    [Fact]
    public void Questions_AreTheSameOnEveryResume()
    {
        Assert.Equal(AttemptShuffle.Questions(QuestionIds, 7), AttemptShuffle.Questions(QuestionIds, 7));
    }

    [Fact]
    public void Questions_AreAPermutationAndTheInputIsNotChanged()
    {
        int[] original = [.. QuestionIds];

        var shuffled = AttemptShuffle.Questions(QuestionIds, 42);

        Assert.Equal(QuestionIds, shuffled.Order());
        Assert.Equal(original, QuestionIds);
    }

    [Fact]
    public void Questions_DifferAcrossSeeds()
    {
        var orders = Enumerable
            .Range(1, 20)
            .Select(seed => string.Join(",", AttemptShuffle.Questions(QuestionIds, seed)))
            .ToHashSet();

        Assert.Equal(20, orders.Count);
    }

    [Fact]
    public void Options_KeepTheirIdsAndTexts()
    {
        var shuffled = AttemptShuffle.Options(Options, seed: 42, questionId: 7);

        Assert.Equal([102, 104, 101, 103], shuffled.Select(o => o.Id));
        // Records compare by value: every option is still paired with its own id, so answers and scoring still match.
        Assert.Equal(Options, shuffled.OrderBy(o => o.Id));
    }

    [Fact]
    public void Options_DependOnTheQuestion()
    {
        // Four options have 24 orders; one seed should not give ten questions the same one.
        var orders = Enumerable
            .Range(1, 10)
            .Select(questionId => string.Join(",", AttemptShuffle.Options(Options, 42, questionId).Select(o => o.Id)))
            .ToHashSet();

        Assert.True(orders.Count > 1);
    }

    [Fact]
    public void NewSeed_IsRandom()
    {
        var seeds = Enumerable.Range(0, 10).Select(_ => AttemptShuffle.NewSeed()).ToHashSet();

        Assert.Equal(10, seeds.Count);
    }
}
