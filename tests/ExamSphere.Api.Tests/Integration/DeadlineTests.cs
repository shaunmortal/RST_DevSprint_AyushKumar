using System.Diagnostics;
using System.Net;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class DeadlineTests(ApiFactory api) : IntegrationTest(api)
{
    // The auto-submit service checks every 5 seconds of real time.
    private static readonly TimeSpan AutoSubmitTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    [DatabaseFact]
    public async Task SavingAnAnswerAtTheDeadline_IsRefused_AndNotScored()
    {
        // Arrange: a 30-minute attempt started at 10:00 ends at 10:30.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], durationMinutes: 30);
        Clock.Set(At("10:00"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        Clock.Set(At("10:30"));

        // Act
        using var response = await SaveAnswersAsync(student, attempt.AttemptId, exam.FiveMarks.Correct);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var result = Assert.Single(await ExamResultsAsync(exam.Id));
        Assert.Equal(AttemptStatus.AutoSubmitted, result.Status);
        Assert.Equal(0, result.ObtainedMarks);
        Assert.Equal(3, result.UnansweredCount);
    }

    [DatabaseFact]
    public async Task AnswersSavedBeforeTheDeadline_AreScored_WhenTheServerSubmitsOnItsOwn()
    {
        // Arrange: a 30-minute attempt started at 10:00; two answers saved at 10:20, never submitted.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], durationMinutes: 30);
        Clock.Set(At("10:00"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        Clock.Set(At("10:20"));
        await SaveAnswersAsync(student, attempt.AttemptId, exam.TwoMarks.Correct, exam.FiveMarks.Correct)
            .ReadAsync<SaveAnswersResponse>();

        // Act: the deadline passes with no request from the student (browser closed).
        Clock.Set(At("10:31"));
        var result = await WaitForResultAsync(exam.Id);

        // Assert
        Assert.Equal(AttemptStatus.AutoSubmitted, result.Status);
        Assert.Equal(At("10:30"), result.SubmittedAtUtc);
        Assert.Equal(7, result.ObtainedMarks);
        Assert.Equal(2, result.CorrectCount);
        Assert.Equal(1, result.UnansweredCount);
    }

    private async Task<ResultDto> WaitForResultAsync(int examId)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            var results = await ExamResultsAsync(examId);
            if (results.Count > 0)
            {
                return Assert.Single(results);
            }

            Assert.True(waited.Elapsed < AutoSubmitTimeout, "The auto-submit service did not finalize the attempt.");
            await Task.Delay(PollInterval);
        }
    }
}
