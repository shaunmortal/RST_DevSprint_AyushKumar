using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Invigilo.Api.Dtos;
using Invigilo.Api.Models;
using Invigilo.Api.Security;

namespace Invigilo.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class ChangePasswordTests(ApiFactory api) : IntegrationTest(api)
{
    private const string ChangedPassword = "Changed@123";

    [DatabaseFact]
    public async Task ChangePassword_GivesThisSessionANewToken_AndEndsTheOthers()
    {
        // Arrange: the client of `student` stands for a session on another computer.
        var student = await NewUserAsync(UserRole.Student);

        // Act
        var renewed = await ChangePasswordAsync(student, NewUserPassword, ChangedPassword).ReadAsync<LoginResponse>();
        using var otherSession = await student.Client.GetAsync("api/auth/me");
        using var thisSession = await ClientWith(renewed.Token).GetAsync("api/auth/me");
        using var oldLogin = await LogInAsync(renewed.User.Email, NewUserPassword);
        using var newLogin = await LogInAsync(renewed.User.Email, ChangedPassword);

        // Assert
        Assert.Equal(student.Id, renewed.User.Id);
        Assert.Equal(HttpStatusCode.Unauthorized, otherSession.StatusCode);
        Assert.Equal(HttpStatusCode.OK, thisSession.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [DatabaseFact]
    public async Task ChangePassword_WithAWrongCurrentPassword_Returns400_AndChangesNothing()
    {
        // Arrange
        var student = await NewUserAsync(UserRole.Student);

        // Act
        using var response = await ChangePasswordAsync(student, "not-the-password", ChangedPassword);
        using var sameSession = await student.Client.GetAsync("api/auth/me");

        // Assert: not 401, which a browser takes as the end of the session.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sameSession.StatusCode);
    }

    [DatabaseFact]
    public async Task ChangePassword_ToATooShortOrTheSamePassword_Returns400()
    {
        // Arrange
        var student = await NewUserAsync(UserRole.Student);

        // Act
        using var tooShort = await ChangePasswordAsync(student, NewUserPassword, "short");
        using var unchanged = await ChangePasswordAsync(student, NewUserPassword, NewUserPassword);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unchanged.StatusCode);
    }

    [DatabaseFact]
    public async Task ChangePassword_WithoutAToken_Returns401()
    {
        // Act
        using var response = await Api.CreateClient()
            .PostAsJsonAsync(
                "api/auth/change-password",
                new ChangePasswordRequest(NewUserPassword, ChangedPassword)
            );

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [DatabaseFact]
    public async Task ChangePassword_WithManyGuesses_IsStoppedForThatUserOnly()
    {
        // Arrange
        var guesses = new RateLimitOptions().PasswordChangesPerMinute;
        var student = await NewUserAsync(UserRole.Student);
        var otherStudent = await NewUserAsync(UserRole.Student);
        for (var guess = 1; guess <= guesses; guess++)
        {
            using var refused = await ChangePasswordAsync(student, $"guess-{guess}", ChangedPassword);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }

        // Act: one request too many, this time with the right password.
        using var stopped = await ChangePasswordAsync(student, NewUserPassword, ChangedPassword);
        using var other = await ChangePasswordAsync(otherStudent, NewUserPassword, ChangedPassword);

        // Assert: both come from the same address, but the limit belongs to the account.
        Assert.Equal(HttpStatusCode.TooManyRequests, stopped.StatusCode);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [DatabaseFact]
    public async Task ChangePassword_SentSeveralTimesAtOnce_SucceedsOnlyOnce()
    {
        // Arrange
        const int requests = 5;
        var student = await NewUserAsync(UserRole.Student);

        // Act: every request knows the old password, but only one of them may replace it.
        var responses = await Task.WhenAll(
            Enumerable
                .Range(1, requests)
                .Select(number => ChangePasswordAsync(student, NewUserPassword, $"{ChangedPassword}-{number}"))
        );

        // Assert
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.DoesNotContain(responses, response => (int)response.StatusCode >= 500);
    }

    private static Task<HttpResponseMessage> ChangePasswordAsync(LoggedInUser user, string current, string changed) =>
        user.Client.PostAsJsonAsync("api/auth/change-password", new ChangePasswordRequest(current, changed));

    private Task<HttpResponseMessage> LogInAsync(string email, string password) =>
        Api.CreateClient().PostAsJsonAsync("api/auth/login", new LoginRequest(email, password));

    private HttpClient ClientWith(string token)
    {
        var client = Api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
