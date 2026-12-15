using System.Net;
using System.Net.Http.Json;

using Invigilo.Api.Dtos;
using Invigilo.Api.Models;

namespace Invigilo.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class AuthTests(ApiFactory api) : IntegrationTest(api)
{
    [DatabaseFact]
    public async Task Login_WithAWrongPassword_Returns401()
    {
        // Arrange
        var anonymous = Api.CreateClient();

        // Act
        using var response = await anonymous.PostAsJsonAsync(
            "api/auth/login",
            new LoginRequest(ExaminerEmail, "not-the-password")
        );

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [DatabaseFact]
    public async Task ProtectedEndpoint_WithoutAToken_Returns401()
    {
        // Arrange
        var anonymous = Api.CreateClient();

        // Act
        using var response = await anonymous.GetAsync("api/student/exams");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Student_CallingExaminerAndAdminEndpoints_Gets403()
    {
        // Arrange
        var student = await StudentAsync(1);

        // Act
        using var examinerEndpoint = await student.Client.GetAsync("api/exams");
        using var adminEndpoint = await student.Client.GetAsync("api/users");

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, examinerEndpoint.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, adminEndpoint.StatusCode);
    }

    [DatabaseFact]
    public async Task Token_IsRefusedOnTheNextRequest_OnceTheAccountIsDeactivated()
    {
        // Arrange
        var student = await NewUserAsync(UserRole.Student);
        var admin = await AdminAsync();
        using var before = await student.Client.GetAsync("api/student/exams");

        // Act
        await admin
            .Client.PatchAsJsonAsync($"api/users/{student.Id}/status", new UpdateUserStatusRequest(false))
            .ReadAsync<UserDto>();
        using var after = await student.Client.GetAsync("api/student/exams");

        // Assert: the token has not expired, but the account behind it is no longer active.
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [DatabaseFact]
    public async Task Token_IsRefusedOnTheNextRequest_OnceTheAdminResetsThePassword()
    {
        // Arrange
        var student = await NewUserAsync(UserRole.Student);
        var admin = await AdminAsync();
        var user = await admin.Client.GetAsync($"api/users/{student.Id}").ReadAsync<UserDto>();
        using var before = await student.Client.GetAsync("api/student/exams");

        // Act
        await admin
            .Client.PutAsJsonAsync(
                $"api/users/{student.Id}",
                new UpdateUserRequest(user.FullName, user.Email, UserRole.Student, "Changed@123"),
                ApiJson.Options
            )
            .ReadAsync<UserDto>();
        using var after = await student.Client.GetAsync("api/student/exams");

        // Assert: whoever still holds a token from the old password is out.
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [DatabaseFact]
    public async Task Examiner_ResultsList_LeavesOutAnotherExaminersExams()
    {
        // Arrange: a submitted result in an exam of the demo examiner.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        await SubmitAsync(student, attempt.AttemptId).ReadAsync<SubmitResponse>();
        var otherExaminer = await NewUserAsync(UserRole.Examiner);

        // Act
        var othersResults = await otherExaminer.Client.GetAsync("api/results").ReadAsync<List<ResultDto>>();
        var ownersResults = await (await ExaminerAsync()).Client.GetAsync("api/results").ReadAsync<List<ResultDto>>();

        // Assert
        Assert.DoesNotContain(othersResults, result => result.ExamId == exam.Id);
        Assert.Contains(ownersResults, result => result.ExamId == exam.Id);
    }

    [DatabaseFact]
    public async Task Examiner_CannotSeeAnotherExaminersExam()
    {
        // Arrange: an exam of the demo examiner, and a second examiner added by the admin.
        const string otherEmail = "examiner2@invigilo.test";
        const string otherPassword = "Examiner2@123";
        var exam = await CreateExamAsync([await StudentAsync(1)]);
        var admin = await AdminAsync();
        await admin
            .Client.PostAsJsonAsync(
                "api/users",
                new CreateUserRequest("Second Examiner", otherEmail, otherPassword, UserRole.Examiner),
                ApiJson.Options
            )
            .ReadAsync<UserDto>();
        var otherExaminer = await Api.LoginAsync(otherEmail, otherPassword);

        // Act
        var listed = await otherExaminer.Client.GetAsync("api/exams").ReadAsync<List<ExamSummaryDto>>();
        using var opened = await otherExaminer.Client.GetAsync($"api/exams/{exam.Id}");
        using var results = await otherExaminer.Client.GetAsync($"api/results?examId={exam.Id}");

        // Assert: 404, so the other examiner cannot even tell that the exam exists.
        Assert.DoesNotContain(listed, summary => summary.Id == exam.Id);
        Assert.Equal(HttpStatusCode.NotFound, opened.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, results.StatusCode);
    }
}
