using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class QuestionRulesTests
{
    private static readonly QuestionRequest Valid = new(
        SubjectId: 1,
        Text: "Which keyword declares a constant in C#?",
        Marks: 2,
        Difficulty: Difficulty.Easy,
        Options: ["const", "static", "var", "let"],
        CorrectOptionIndex: 0
    );

    [Fact]
    public void FindProblems_IsEmptyForAValidQuestion()
    {
        var problems = QuestionService.FindProblems(Valid);

        Assert.Empty(problems);
    }

    [Fact]
    public void FindProblems_TreatsOptionsThatDifferOnlyInCaseOrSpacesAsDuplicates()
    {
        var problems = QuestionService.FindProblems(Valid with { Options = ["const", " CONST ", "var", "let"] });

        Assert.Equal(["All four options must be different."], problems);
    }

    [Theory]
    [InlineData("const", "", "var", "let")]
    [InlineData("const", "   ", "var", "let")]
    public void FindProblems_ReportsEmptyOptions(string a, string b, string c, string d)
    {
        var problems = QuestionService.FindProblems(Valid with { Options = [a, b, c, d] });

        Assert.Equal(["Each option must be between 1 and 500 characters."], problems);
    }

    [Fact]
    public void FindProblems_ReportsAWrongNumberOfOptions()
    {
        var problems = QuestionService.FindProblems(Valid with { Options = ["const", "static", "var"] });

        Assert.Equal(["A question must have exactly 4 options."], problems);
    }

    [Fact]
    public void FindProblems_ReportsRequestAttributeAndOptionProblemsTogether()
    {
        var problems = QuestionService.FindProblems(
            Valid with
            {
                Marks = 101,
                CorrectOptionIndex = 4,
                Options = ["a", "a", "b", "c"],
            }
        );

        Assert.Equal(
            [
                "The field Marks must be between 1 and 100.",
                "The field CorrectOptionIndex must be between 0 and 3.",
                "All four options must be different.",
            ],
            problems
        );
    }

    [Fact]
    public void NewQuestion_TrimsTheTextsAndMarksTheCorrectOption()
    {
        var createdAt = new DateTime(2026, 12, 15, 6, 0, 0, DateTimeKind.Utc);
        var request = Valid with { Text = "  Which keyword declares a constant?  ", Options = [" a ", "b", "c", "d"] };

        var question = QuestionService.NewQuestion(request with { CorrectOptionIndex = 2 }, examinerId: 7, createdAt);

        Assert.Equal("Which keyword declares a constant?", question.Text);
        Assert.Equal(["a", "b", "c", "d"], question.Options.Select(o => o.Text));
        Assert.Equal([3], question.Options.Where(o => o.IsCorrect).Select(o => o.DisplayOrder));
        Assert.Equal((7, createdAt), (question.CreatedById, question.CreatedAtUtc));
    }
}
