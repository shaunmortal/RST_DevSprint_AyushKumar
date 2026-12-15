namespace ExamSphere.Api.Services;

public sealed record ScoringQuestion(int QuestionId, int Marks, int CorrectOptionId);

public sealed record ScoreSummary(
    int TotalMarks,
    int ObtainedMarks,
    decimal Percentage,
    bool IsPassed,
    int CorrectCount,
    int WrongCount,
    int UnansweredCount
);

/// <summary>Pure MCQ evaluation with no database access, so it is easy to unit test.</summary>
public static class Scoring
{
    /// <summary>
    /// A correct answer earns the question's marks. Wrong and unanswered questions earn zero
    /// (no negative marking). Passed when obtained marks reach the passing marks.
    /// </summary>
    public static ScoreSummary Evaluate(
        IReadOnlyList<ScoringQuestion> questions,
        IReadOnlyDictionary<int, int?> selectedOptionByQuestion,
        int passingMarks
    )
    {
        var obtained = 0;
        var correct = 0;
        var wrong = 0;
        var unanswered = 0;

        foreach (var question in questions)
        {
            if (!selectedOptionByQuestion.TryGetValue(question.QuestionId, out var selected) || selected is null)
            {
                unanswered++;
            }
            else if (selected == question.CorrectOptionId)
            {
                correct++;
                obtained += question.Marks;
            }
            else
            {
                wrong++;
            }
        }

        var total = questions.Sum(q => q.Marks);
        var percentage = total == 0 ? 0m : Math.Round(obtained * 100m / total, 2);
        return new ScoreSummary(total, obtained, percentage, obtained >= passingMarks, correct, wrong, unanswered);
    }
}
