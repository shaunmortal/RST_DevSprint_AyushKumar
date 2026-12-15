using System.Net;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class SubmitTests(ApiFactory api) : IntegrationTest(api)
{
    [DatabaseFact]
    public async Task SubmittingTwiceAtTheSameTime_StoresOneResult()
    {
        // Arrange
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();

        // Act: a double click sends both submits at once.
        var responses = await Task.WhenAll(
            SubmitAsync(student, attempt.AttemptId),
            SubmitAsync(student, attempt.AttemptId)
        );

        // Assert
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        Assert.Single(await ExamResultsAsync(exam.Id));
    }

    [DatabaseFact]
    public async Task StartingAgain_AfterSubmitting_IsRefused()
    {
        // Arrange: one attempt per student, and it is already submitted.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        await SubmitAsync(student, attempt.AttemptId).ReadAsync<SubmitResponse>();

        // Act
        using var response = await StartAttemptAsync(student, exam.Id);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single(await ExamResultsAsync(exam.Id));
    }

    [DatabaseFact]
    public async Task Score_TakesOffTheWrongAnswerAndUnansweredPenalties()
    {
        // Arrange: 2 marks off per wrong answer and 1 per unanswered question.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], wrongAnswerPenalty: 2, unansweredPenalty: 1);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        await SaveAnswersAsync(student, attempt.AttemptId, exam.FiveMarks.Correct, exam.TwoMarks.Wrong)
            .ReadAsync<SaveAnswersResponse>();

        // Act
        var submitted = await SubmitAsync(student, attempt.AttemptId).ReadAsync<SubmitResponse>();

        // Assert: 5 for the right answer, -2 for the wrong one, -1 for the unanswered one = 2 of 10.
        Assert.Equal(AttemptStatus.Submitted, submitted.Status);
        var result = Assert.Single(await ExamResultsAsync(exam.Id));
        Assert.Equal(2, result.ObtainedMarks);
        Assert.Equal(20m, result.Percentage);
        Assert.False(result.IsPassed);
        Assert.Equal((1, 1, 1), (result.CorrectCount, result.WrongCount, result.UnansweredCount));
    }

    [DatabaseFact]
    public async Task Score_NeverGoesBelowZero()
    {
        // Arrange: three wrong answers at 2 marks off each would be -6.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], wrongAnswerPenalty: 2);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        await SaveAnswersAsync(
                student,
                attempt.AttemptId,
                exam.TwoMarks.Wrong,
                exam.ThreeMarks.Wrong,
                exam.FiveMarks.Wrong
            )
            .ReadAsync<SaveAnswersResponse>();

        // Act
        await SubmitAsync(student, attempt.AttemptId).ReadAsync<SubmitResponse>();

        // Assert
        var result = Assert.Single(await ExamResultsAsync(exam.Id));
        Assert.Equal(0, result.ObtainedMarks);
        Assert.Equal(0m, result.Percentage);
        Assert.Equal(3, result.WrongCount);
    }
}
