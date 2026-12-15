using System.Net;
using System.Net.Http.Json;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Tests.Integration;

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
    public async Task Examiner_CannotSeeAnotherExaminersExam()
    {
        // Arrange: an exam of the demo examiner, and a second examiner added by the admin.
        const string otherEmail = "examiner2@examsphere.test";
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
