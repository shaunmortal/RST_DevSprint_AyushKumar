using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class ScoringTests
{
    // Three questions worth 2, 3 and 5 marks; the correct option ids are 11, 21 and 31.
    private static readonly List<ScoringQuestion> Questions =
    [
        new(QuestionId: 1, Marks: 2, CorrectOptionId: 11),
        new(QuestionId: 2, Marks: 3, CorrectOptionId: 21),
        new(QuestionId: 3, Marks: 5, CorrectOptionId: 31),
    ];

    [Fact]
    public void AllCorrect_GivesFullMarksAndPass()
    {
        var answers = new Dictionary<int, int?> { [1] = 11, [2] = 21, [3] = 31 };

        var score = Scoring.Evaluate(Questions, answers, passingMarks: 4);

        Assert.Equal(new ScoreSummary(10, 10, 100m, true, 3, 0, 0), score);
    }

    [Fact]
    public void WrongAndUnanswered_GiveZeroMarks()
    {
        // Question 1 correct, question 2 wrong, question 3 cleared (null).
        var answers = new Dictionary<int, int?> { [1] = 11, [2] = 22, [3] = null };

        var score = Scoring.Evaluate(Questions, answers, passingMarks: 4);

        Assert.Equal(2, score.ObtainedMarks);
        Assert.Equal(1, score.CorrectCount);
        Assert.Equal(1, score.WrongCount);
        Assert.Equal(1, score.UnansweredCount);
        Assert.False(score.IsPassed);
    }

    [Fact]
    public void NoAnswersSaved_CountsEveryQuestionAsUnanswered()
    {
        var score = Scoring.Evaluate(Questions, new Dictionary<int, int?>(), passingMarks: 4);

        Assert.Equal(new ScoreSummary(10, 0, 0m, false, 0, 0, 3), score);
    }

    [Fact]
    public void ExactlyPassingMarks_Passes()
    {
        var answers = new Dictionary<int, int?> { [3] = 31 };

        var score = Scoring.Evaluate(Questions, answers, passingMarks: 5);

        Assert.True(score.IsPassed);
    }

    [Fact]
    public void WrongAnswerPenalty_IsTakenForEachWrongAnswer()
    {
        // Question 1 correct (+2), question 2 wrong (-1), question 3 cleared (0).
        var answers = new Dictionary<int, int?> { [1] = 11, [2] = 22, [3] = null };

        var score = Scoring.Evaluate(Questions, answers, passingMarks: 1, new MarkingRules(1, 0));

        Assert.Equal(new ScoreSummary(10, 1, 10m, true, 1, 1, 1), score);
    }

    [Fact]
    public void UnansweredPenalty_IsTakenForEachUnansweredQuestion()
    {
        // Question 1 correct (+2), question 2 wrong (0), question 3 never answered (-1).
        var answers = new Dictionary<int, int?> { [1] = 11, [2] = 22 };

        var score = Scoring.Evaluate(Questions, answers, passingMarks: 2, new MarkingRules(0, 1));

        Assert.Equal(1, score.ObtainedMarks);
        Assert.False(score.IsPassed);
    }

    [Fact]
    public void Penalties_NeverTakeTheTotalBelowZero()
    {
        // Two wrong answers and one unanswered question: 0 - 3 - 3 - 3 marks.
        var answers = new Dictionary<int, int?> { [1] = 12, [2] = 22 };

        var score = Scoring.Evaluate(Questions, answers, passingMarks: 4, new MarkingRules(3, 3));

        Assert.Equal(new ScoreSummary(10, 0, 0m, false, 0, 2, 1), score);
    }

    [Fact]
    public void ReviewMarks_DoNotChangeTheScore()
    {
        // Question 1 wrong and marked (-1), question 2 only marked (unanswered, -1), question 3 correct and marked (+5).
        StudentAnswer[] marked =
        [
            new() { QuestionId = 1, SelectedOptionId = 12, MarkedForReview = true },
            new() { QuestionId = 2, MarkedForReview = true },
            new() { QuestionId = 3, SelectedOptionId = 31, MarkedForReview = true },
        ];
        var unmarked = Array.ConvertAll(
            marked,
            a => new StudentAnswer { QuestionId = a.QuestionId, SelectedOptionId = a.SelectedOptionId }
        );
        var rules = new MarkingRules(WrongAnswerPenalty: 1, UnansweredPenalty: 1);

        var markedScore = Scoring.Evaluate(Questions, Scoring.SelectedOptions(marked), passingMarks: 3, rules);
        var unmarkedScore = Scoring.Evaluate(Questions, Scoring.SelectedOptions(unmarked), passingMarks: 3, rules);

        Assert.Equal(new ScoreSummary(10, 3, 30m, true, 1, 1, 1), markedScore);
        Assert.Equal(unmarkedScore, markedScore);
    }

    [Fact]
    public void Percentage_IsRoundedToTwoDecimals()
    {
        // 2 out of 15 = 13.333...%
        List<ScoringQuestion> questions = [new(1, 2, 11), new(2, 13, 21)];
        var answers = new Dictionary<int, int?> { [1] = 11 };

        var score = Scoring.Evaluate(questions, answers, passingMarks: 6);

        Assert.Equal(13.33m, score.Percentage);
    }
}
