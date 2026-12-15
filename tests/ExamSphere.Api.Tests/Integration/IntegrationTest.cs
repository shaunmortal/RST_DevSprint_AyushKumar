namespace ExamSphere.Api.Tests.Integration;

/// <summary>Shared steps for the integration tests.</summary>
public abstract class IntegrationTest(ApiFactory api)
{
    // Demo accounts created by DbSeeder (also listed in the README).
    protected const string ExaminerEmail = "examiner@examsphere.test";
    private const string StudentPassword = "Student@123";

    protected ApiFactory Api => api;

    protected Task<LoggedInUser> StudentAsync(int number) =>
        api.LoginAsync($"student{number}@examsphere.test", StudentPassword);
}
