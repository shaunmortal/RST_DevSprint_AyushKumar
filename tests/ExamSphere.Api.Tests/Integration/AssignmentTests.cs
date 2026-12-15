using System.Net;
using System.Net.Http.Json;

using ExamSphere.Api.Data;
using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExamSphere.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class AssignmentTests(ApiFactory api) : IntegrationTest(api)
{
    [DatabaseFact]
    public async Task StudentList_CanStillChange_AfterAStudentWhoStartedIsDeactivated()
    {
        // Arrange: a new student starts the exam, then the admin deactivates them.
        var admin = await AdminAsync();
        var email = $"starter-{Guid.NewGuid():N}@examsphere.test";
        const string password = "Starter@123";
        await admin
            .Client.PostAsJsonAsync(
                "api/users",
                new CreateUserRequest("Deactivated Starter", email, password, UserRole.Student),
                ApiJson.Options
            )
            .ReadAsync<UserDto>();
        var starter = await Api.LoginAsync(email, password);
        var lateStudent = await StudentAsync(2);
        var exam = await CreateExamAsync([starter]);
        Clock.Set(At("10:10"));
        await StartAttemptAsync(starter, exam.Id).ReadAsync<AttemptDto>();
        await admin
            .Client.PatchAsJsonAsync($"api/users/{starter.Id}/status", new UpdateUserStatusRequest(false))
            .ReadAsync<UserDto>();
        var examiner = await ExaminerAsync();

        // Act: keep the deactivated starter and add a late student.
        var detail = await examiner
            .Client.PutAsJsonAsync(
                $"api/exams/{exam.Id}/students",
                new AssignStudentsRequest([starter.Id, lateStudent.Id])
            )
            .ReadAsync<ExamDetailDto>();

        // Assert
        Assert.Equal(new[] { starter.Id, lateStudent.Id }.Order(), detail.Students.Select(s => s.Id).Order());
    }

    [DatabaseFact]
    public async Task RemovingAStudent_WaitsForAStartInProgress_AndThenIsRefused()
    {
        // Arrange: a start in progress holds FOR SHARE on the exam row and has inserted its attempt.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var examiner = await ExaminerAsync();
        await using var scope = Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var start = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM \"Examinations\" WHERE \"Id\" = {exam.Id} FOR SHARE");
        db.ExamAttempts.Add(
            new ExamAttempt
            {
                ExaminationId = exam.Id,
                StudentId = student.Id,
                StartedAtUtc = At("10:10"),
                DeadlineUtc = At("11:00"),
                Status = AttemptStatus.InProgress,
            }
        );
        await db.SaveChangesAsync();

        // Act: the examiner removes the student while that start has not committed yet.
        var removal = examiner.Client.PutAsJsonAsync(
            $"api/exams/{exam.Id}/students",
            new AssignStudentsRequest([])
        );
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        var finishedBeforeTheStart = removal.IsCompleted;
        await start.CommitAsync();
        using var response = await removal;

        // Assert: the removal waited for the start, then saw its attempt.
        Assert.False(finishedBeforeTheStart);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
