using System.Net;
using System.Net.Http.Json;

using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invigilo.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class ExamEditTests(ApiFactory api) : IntegrationTest(api)
{
    [DatabaseFact]
    public async Task Edit_ThatWaitsForTheExamLock_StartsFromTheQuestionsCommittedMeanwhile()
    {
        // Arrange: another change holds the exam row lock and removes the 5-mark question.
        var exam = await CreateExamAsync([await StudentAsync(1)]);
        var examiner = (await ExaminerAsync()).Client;
        var before = await examiner.GetAsync($"api/exams/{exam.Id}").ReadAsync<ExamDetailDto>();
        await using var scope = Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var otherChange = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM \"Examinations\" WHERE \"Id\" = {exam.Id} FOR UPDATE");
        await db.Database.ExecuteSqlAsync(
            $"DELETE FROM \"ExamQuestions\" WHERE \"ExaminationId\" = {exam.Id} AND \"QuestionId\" = {exam.FiveMarks.Id}"
        );

        // Act: the examiner keeps the 2- and 5-mark questions while that change has not committed yet.
        var edit = examiner.PutAsJsonAsync(
            $"api/exams/{exam.Id}",
            new ExamRequest(
                Title: before.Exam.Title,
                Description: null,
                SubjectId: before.SubjectId,
                QuestionIds: [exam.TwoMarks.Id, exam.FiveMarks.Id],
                PassingMarks: PassingMarks,
                StartAt: At("10:00"),
                EndAt: At("11:00"),
                DurationMinutes: null,
                StudentIds: [.. before.Students.Select(student => student.Id)],
                IsPublished: true,
                RequireCamera: false,
                WrongAnswerPenalty: 0,
                UnansweredPenalty: 0,
                ShuffleQuestions: false,
                ShuffleOptions: false,
                ExaminerId: null
            )
        );
        await Task.Delay(TimeSpan.FromMilliseconds(300));
        await otherChange.CommitAsync();
        var after = await edit.ReadAsync<ExamDetailDto>();

        // Assert: the edit saw the removal, so it added the 5-mark question back and the total matches.
        Assert.Equal(
            new[] { exam.TwoMarks.Id, exam.FiveMarks.Id }.Order(),
            after.Questions.Select(question => question.QuestionId).Order()
        );
        Assert.Equal(7, after.Exam.TotalMarks);
    }

    [DatabaseFact]
    public async Task ChangingTheSubject_OfAQuestionInAnExam_IsRefused()
    {
        // Arrange
        var exam = await CreateExamAsync([await StudentAsync(1)]);
        var examiner = (await ExaminerAsync()).Client;
        var otherSubject = await examiner
            .PostAsJsonAsync("api/subjects", new SubjectRequest($"Subject {Guid.NewGuid():N}", null))
            .ReadAsync<SubjectDto>();
        var request = new QuestionRequest(
            otherSubject.Id,
            "A question worth 2 marks",
            Marks: 2,
            Difficulty.Easy,
            ["A", "B", "C", "D"],
            CorrectOptionIndex: 0
        );

        // Act
        using var response = await examiner.PutAsJsonAsync(
            $"api/questions/{exam.TwoMarks.Id}",
            request,
            ApiJson.Options
        );

        // Assert: an exam holds questions of its own subject only, so it could not be saved again.
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [DatabaseFact]
    public async Task PublishingADraft_AfterItsEndTime_IsRefused()
    {
        // Arrange
        var exam = await CreateExamAsync([await StudentAsync(1)]);
        var examiner = (await ExaminerAsync()).Client;
        var path = $"api/exams/{exam.Id}/publish";
        await examiner.PatchAsJsonAsync(path, new PublishRequest(false)).ReadAsync<ExamDetailDto>();
        Clock.Set(At("11:00"));

        // Act
        using var response = await examiner.PatchAsJsonAsync(path, new PublishRequest(true));

        // Assert: no student could start it any more.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
