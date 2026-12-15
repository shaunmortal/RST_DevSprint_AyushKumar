using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

public sealed record ScoringQuestion(int QuestionId, int Marks, int CorrectOptionId);

/// <summary>
/// Marks taken away for each wrong answer and for each unanswered question, as configured on the exam.
/// The default (0, 0) gives wrong and unanswered questions zero marks.
/// </summary>
public readonly record struct MarkingRules(int WrongAnswerPenalty, int UnansweredPenalty);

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
    /// A correct answer earns the question's marks. A wrong answer and an unanswered question lose the
    /// penalty set in <paramref name="rules"/> (zero by default). The total never goes below zero.
    /// Passed when obtained marks reach the passing marks.
    /// </summary>
    public static ScoreSummary Evaluate(
        IReadOnlyList<ScoringQuestion> questions,
        IReadOnlyDictionary<int, int?> selectedOptionByQuestion,
        int passingMarks,
        MarkingRules rules = default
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
                obtained -= rules.UnansweredPenalty;
            }
            else if (selected == question.CorrectOptionId)
            {
                correct++;
                obtained += question.Marks;
            }
            else
            {
                wrong++;
                obtained -= rules.WrongAnswerPenalty;
            }
        }

        // Penalties cannot make the total negative, so the percentage stays between 0 and 100.
        obtained = Math.Max(0, obtained);

        var total = questions.Sum(q => q.Marks);
        var percentage = total == 0 ? 0m : Math.Round(obtained * 100m / total, 2);
        return new ScoreSummary(total, obtained, percentage, obtained >= passingMarks, correct, wrong, unanswered);
    }

    /// <summary>
    /// The selected option per question, from the saved answers. The review mark is left out on purpose: an
    /// answered question is scored the same with or without it, and a question with only a mark is unanswered.
    /// </summary>
    public static Dictionary<int, int?> SelectedOptions(IEnumerable<StudentAnswer> savedAnswers) =>
        savedAnswers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);
}
