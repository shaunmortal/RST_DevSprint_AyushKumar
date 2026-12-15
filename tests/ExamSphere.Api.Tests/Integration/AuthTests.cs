using System.Net;
using System.Net.Http.Json;

using ExamSphere.Api.Dtos;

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
}
