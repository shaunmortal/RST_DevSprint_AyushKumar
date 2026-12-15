using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

using Invigilo.Api.Dtos;
using Invigilo.Api.Models;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Invigilo.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class UserImportTests(ApiFactory api) : IntegrationTest(api)
{
    private const string Password = "Imported@123";

    [DatabaseFact]
    public async Task ValidFile_CreatesUsersWhoCanLogIn()
    {
        // Arrange: no role for the first user, and capitals in the email of the second.
        var admin = await AdminAsync();
        var (first, second) = (NewEmail(), NewEmail());

        // Act
        using var response = await ImportAsync(
            admin.Client,
            $"Neha Singh,{first},{Password},",
            $"Arjun Rao,{second.ToUpperInvariant()},{Password},Examiner"
        );
        var result = await response.Content.ReadFromJsonAsync<CsvImportResponse>();
        var student = await LoginAsync(Api, first).ReadAsync<LoginResponse>();
        var examiner = await LoginAsync(Api, second).ReadAsync<LoginResponse>();

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, result?.ImportedCount);
        Assert.Equal(("Neha Singh", UserRole.Student), (student.User.FullName, student.User.Role));
        Assert.Equal(("Arjun Rao", UserRole.Examiner), (examiner.User.FullName, examiner.User.Role));
    }

    [DatabaseFact]
    public async Task OneInvalidRow_ImportsNothing_AndNamesTheLine()
    {
        // Arrange
        var admin = await AdminAsync();
        var validEmail = NewEmail();

        // Act
        using var response = await ImportAsync(
            admin.Client,
            $"Neha Singh,{validEmail},{Password},Student",
            $"Arjun Rao,{NewEmail()},short,Student"
        );
        using var login = await LoginAsync(Api, validEmail);

        // Assert: the valid row above it was not saved either.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = Assert.Single(await RowErrorsAsync(response));
        Assert.Equal(3, problem.Line);
        Assert.Contains("Password", problem.Message, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [DatabaseFact]
    public async Task EmailsThatExistOrAreRepeated_AreReportedTogetherByLine()
    {
        // Arrange
        var admin = await AdminAsync();
        var repeated = NewEmail();

        // Act
        using var response = await ImportAsync(
            admin.Client,
            $"Neha Singh,{repeated},{Password},",
            $"Priya Sharma,{ExaminerEmail.ToUpperInvariant()},{Password},Examiner",
            $"Neha Again,{repeated.ToUpperInvariant()},{Password},"
        );

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            [
                new CsvLineError(3, "Another user already uses this email."),
                new CsvLineError(4, "This email is already on line 2."),
            ],
            await RowErrorsAsync(response)
        );
    }

    [DatabaseFact]
    public async Task EmailTakenWhileTheImportRuns_Returns409_AndImportsNothing()
    {
        // Arrange: the password hasher runs after the emails were checked, so it is where another request gets in.
        var admin = await AdminAsync();
        var (adminEmail, free, taken) = (NewEmail(), NewEmail(), NewEmail());
        await ImportAsync(admin.Client, $"Second Admin,{adminEmail},{Password},Admin").ReadAsync<CsvImportResponse>();
        var takeEmail = new Lazy<HttpStatusCode>(() =>
        {
            var request = new CreateUserRequest("Quicker Request", taken, Password, UserRole.Student);
            using var created = admin
                .Client.PostAsJsonAsync("api/users", request, ApiJson.Options)
                .GetAwaiter()
                .GetResult();
            return created.StatusCode;
        });
        await using var racingApi = Api.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IPasswordHasher<User>>(new InterruptedHasher(() => _ = takeEmail.Value))
            )
        );
        var racingAdmin = await LoginAsync(racingApi, adminEmail).ReadAsync<LoginResponse>();
        var client = racingApi.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", racingAdmin.Token);

        // Act
        using var response = await ImportAsync(
            client,
            $"Neha Singh,{free},{Password},",
            $"Arjun Rao,{taken},{Password},"
        );
        using var login = await LoginAsync(Api, free);

        // Assert
        Assert.Equal(HttpStatusCode.Created, takeEmail.Value);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [DatabaseFact]
    public async Task TooManyRows_AreRefused()
    {
        // Arrange
        var admin = await AdminAsync();
        var rows = Enumerable.Range(0, 201).Select(_ => $"Neha Singh,{NewEmail()},{Password},").ToArray();

        // Act
        using var response = await ImportAsync(admin.Client, rows);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("A file can contain at most 200 users; this one has 201.", problem?.Detail);
    }

    [DatabaseFact]
    public async Task Examiner_CannotImportUsers()
    {
        // Arrange
        var examiner = await ExaminerAsync();
        var email = NewEmail();

        // Act
        using var import = await ImportAsync(examiner.Client, $"Neha Singh,{email},{Password},Admin");
        using var template = await examiner.Client.GetAsync("api/users/import/template");
        using var login = await LoginAsync(Api, email);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, import.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, template.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    private static string NewEmail() => $"import-{Guid.NewGuid():N}@invigilo.test";

    /// <summary>Uploads a file with the column headings on line 1 and these rows from line 2 on.</summary>
    private static Task<HttpResponseMessage> ImportAsync(HttpClient client, params string[] rows)
    {
        var csv = string.Join("\r\n", ["fullName,email,password,role", .. rows]);
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "users.csv" },
        };
        return client.PostAsync("api/users/import", form);
    }

    /// <summary>A login that may fail, unlike <see cref="ApiFactory.LoginAsync"/>.</summary>
    private static Task<HttpResponseMessage> LoginAsync(WebApplicationFactory<Program> api, string email) =>
        api.CreateClient().PostAsJsonAsync("api/auth/login", new LoginRequest(email, Password));

    private static async Task<List<CsvLineError>> RowErrorsAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ImportProblem>())!.RowErrors;

    private sealed record ImportProblem(List<CsvLineError> RowErrors);

    /// <summary>Runs something else before it hashes a password.</summary>
    private sealed class InterruptedHasher(Action interruption) : PasswordHasher<User>
    {
        public override string HashPassword(User user, string password)
        {
            interruption();
            return base.HashPassword(user, password);
        }
    }
}
