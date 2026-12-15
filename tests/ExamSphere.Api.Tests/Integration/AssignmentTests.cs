using System.Net.Http.Json;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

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
}
