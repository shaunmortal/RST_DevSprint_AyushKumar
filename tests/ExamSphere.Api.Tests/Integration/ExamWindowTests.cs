using System.Net;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class ExamWindowTests(ApiFactory api) : IntegrationTest(api)
{
    [DatabaseFact]
    public async Task Start_BeforeTheWindowOpens_IsRefused()
    {
        // Arrange
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("09:59:59"));

        // Act
        using var response = await StartAttemptAsync(student, exam.Id);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Start_OnceTheWindowHasClosed_IsRefused()
    {
        // Arrange
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("11:00"));

        // Act
        using var response = await StartAttemptAsync(student, exam.Id);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Start_InsideTheWindow_EndsAfterTheDuration()
    {
        // Arrange
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], durationMinutes: 30);
        Clock.Set(At("10:05"));

        // Act
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();

        // Assert
        Assert.Equal(AttemptStatus.InProgress, attempt.Status);
        Assert.Equal(At("10:05"), attempt.StartedAtUtc);
        Assert.Equal(At("10:35"), attempt.DeadlineUtc);
    }

    [DatabaseFact]
    public async Task LateJoiner_EndsAtTheExamEnd_NotStartPlusDuration()
    {
        // Arrange: 60 minutes from 10:40 would be 11:40, but the exam closes at 11:00.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], durationMinutes: 60);
        Clock.Set(At("10:40"));

        // Act
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();

        // Assert
        Assert.Equal(At("11:00"), attempt.DeadlineUtc);
    }
}
