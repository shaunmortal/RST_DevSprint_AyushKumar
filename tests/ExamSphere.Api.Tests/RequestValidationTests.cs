using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Tests;

public class RequestValidationTests
{
    private static readonly QuestionRequest ValidQuestion = new(
        SubjectId: 1,
        Text: "Which keyword declares a constant in C#?",
        Marks: 2,
        Difficulty: Difficulty.Easy,
        Options: ["const", "static", "var", "let"],
        CorrectOptionIndex: 0
    );

    [Fact]
    public void Errors_IsEmptyForAValidRequest()
    {
        var errors = RequestValidation.Errors(ValidQuestion);

        Assert.Empty(errors);
    }

    [Fact]
    public void Errors_AppliesTheAttributesOfTheRecordParameters()
    {
        var request = ValidQuestion with { Text = "Hi?", Marks = 0, Difficulty = null };

        var errors = RequestValidation.Errors(request);

        Assert.Equal(
            [
                "The field Text must be a string with a minimum length of 5 and a maximum length of 2000.",
                "The field Marks must be between 1 and 100.",
                "The Difficulty field is required.",
            ],
            errors
        );
    }
}
