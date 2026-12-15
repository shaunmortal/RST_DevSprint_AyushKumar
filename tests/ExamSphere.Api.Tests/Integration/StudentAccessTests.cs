using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class StudentAccessTests(ApiFactory api) : IntegrationTest(api)
{
    [DatabaseFact]
    public async Task Student_CannotOpenAnswerOrSubmitAnotherStudentsAttempt()
    {
        // Arrange: only the owner is assigned, and their attempt is in progress.
        var owner = await StudentAsync(1);
        var other = await StudentAsync(2);
        var exam = await CreateExamAsync([owner]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(owner, exam.Id).ReadAsync<AttemptDto>();

        // Act
        using var open = await StartAttemptAsync(other, exam.Id);
        using var answer = await SaveAnswersAsync(other, attempt.AttemptId, exam.FiveMarks.Wrong);
        using var submit = await SubmitAsync(other, attempt.AttemptId);

        // Assert: 404, so the other student cannot even tell that the attempt exists.
        Assert.Equal(HttpStatusCode.NotFound, open.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, submit.StatusCode);
        var ownersAttempt = await StartAttemptAsync(owner, exam.Id).ReadAsync<AttemptDto>();
        Assert.Equal(AttemptStatus.InProgress, ownersAttempt.Status);
        Assert.All(ownersAttempt.Questions, question => Assert.Null(question.SelectedOptionId));
    }

    [DatabaseFact]
    public async Task AttemptPayload_NeverIncludesTheCorrectAnswers()
    {
        // Arrange
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));

        // Act
        using var response = await StartAttemptAsync(student, exam.Id);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        // Assert: all 12 options arrive, but no field anywhere says which one is correct.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var options = payload
            .RootElement.GetProperty("questions")
            .EnumerateArray()
            .SelectMany(question => question.GetProperty("options").EnumerateArray());
        Assert.Equal(12, options.Count());
        Assert.DoesNotContain(
            PropertyNames(payload.RootElement),
            name => name.Contains("correct", StringComparison.OrdinalIgnoreCase)
        );
    }

    [DatabaseFact]
    public async Task Student_SeesTheirResult_OnlyAfterTheExaminerPublishesIt()
    {
        // Arrange: the student answers the 5-mark question correctly and submits.
        var student = await StudentAsync(1);
        var examiner = await ExaminerAsync();
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        await SaveAnswersAsync(student, attempt.AttemptId, exam.FiveMarks.Correct).ReadAsync<SaveAnswersResponse>();
        var submitted = await SubmitAsync(student, attempt.AttemptId).ReadAsync<SubmitResponse>();
        var beforePublishing = await MyResultsAsync(student);

        // Act
        await examiner
            .Client.PatchAsJsonAsync($"api/exams/{exam.Id}/results-publish", new PublishRequest(true))
            .ReadAsync<ExamDetailDto>();
        var afterPublishing = await MyResultsAsync(student);

        // Assert
        Assert.Null(submitted.Result);
        Assert.DoesNotContain(beforePublishing, result => result.ExamId == exam.Id);
        var published = Assert.Single(afterPublishing, result => result.ExamId == exam.Id);
        Assert.Equal(5, published.ObtainedMarks);
    }

    [DatabaseFact]
    public async Task SaveAnswers_WithANullItem_Returns400()
    {
        // Arrange
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        var body = $$"""{ "answers": [{ "questionId": {{exam.TwoMarks.Id}}, "selectedOptionId": {{exam.TwoMarks.CorrectOptionId}} }, null] }""";

        // Act
        using var response = await student.Client.PutAsync(
            $"api/student/attempts/{attempt.AttemptId}/answers",
            new StringContent(body, Encoding.UTF8, "application/json")
        );

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static Task<List<ResultDto>> MyResultsAsync(LoggedInUser student) =>
        student.Client.GetAsync("api/student/results").ReadAsync<List<ResultDto>>();

    private static IEnumerable<string> PropertyNames(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.Object => element
                .EnumerateObject()
                .SelectMany(property => PropertyNames(property.Value).Prepend(property.Name)),
            JsonValueKind.Array => element.EnumerateArray().SelectMany(PropertyNames),
            _ => [],
        };
}
