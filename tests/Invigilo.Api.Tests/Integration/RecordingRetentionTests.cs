using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Models;
using Invigilo.Api.Retention;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Invigilo.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class RecordingRetentionTests(ApiFactory api) : IntegrationTest(api)
{
    private const int RetentionDays = 30;

    // More than one batch of the cleaner.
    private const int ClipCount = 201;

    [DatabaseFact]
    public async Task Recordings_AreDeletedOnceTheRetentionPeriodIsOver_AndTheResultStays()
    {
        // Arrange: a submitted attempt with recordings, in an exam that ended at 11:00.
        var (exam, student) = await SubmittedCameraExamAsync();
        await using var scope = Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Act
        await DeleteExpiredAsync(db, At("11:00").AddDays(RetentionDays), RetentionDays);
        var onTheLastMoment = await CountRecordingsAsync(db, exam.Id);
        await DeleteExpiredAsync(db, At("11:00").AddDays(RetentionDays).AddSeconds(1), RetentionDays);
        var afterwards = await CountRecordingsAsync(db, exam.Id);
        var results = await ExamResultsAsync(exam.Id);

        // Assert
        Assert.Equal((ClipCount, 1), onTheLastMoment);
        Assert.Equal((0, 0), afterwards);
        Assert.Single(results, result => result.StudentId == student.Id);
    }

    [DatabaseFact]
    public async Task Recordings_AreKeptForever_WhenTheRetentionPeriodIsZero()
    {
        // Arrange
        var (exam, _) = await SubmittedCameraExamAsync();
        await using var scope = Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Act
        await DeleteExpiredAsync(db, At("11:00").AddYears(5), days: 0);

        // Assert
        Assert.Equal((ClipCount, 1), await CountRecordingsAsync(db, exam.Id));
    }

    private async Task<(TestExam Exam, LoggedInUser Student)> SubmittedCameraExamAsync()
    {
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], requireCamera: true);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        await SubmitAsync(student, attempt.AttemptId).ReadAsync<SubmitResponse>();

        await using var scope = Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CameraClips.AddRange(Enumerable.Range(0, ClipCount).Select(_ => NewClip(attempt.AttemptId)));
        db.IdentityPhotos.Add(
            new IdentityPhoto
            {
                AttemptId = attempt.AttemptId,
                Pose = IdentityPose.Centre,
                ContentType = "image/jpeg",
                SizeBytes = 1,
                CapturedAtUtc = At("10:10"),
                Data = [1],
            }
        );
        await db.SaveChangesAsync();
        return (exam, student);
    }

    private static CameraClip NewClip(int attemptId) =>
        new()
        {
            AttemptId = attemptId,
            RecordedFromUtc = At("10:10"),
            RecordedToUtc = At("10:11"),
            ReceivedAtUtc = At("10:11"),
            ContentType = "video/webm",
            SizeBytes = 1,
            Data = [1],
        };

    /// <summary>Uses its own clock, so the other services of the API do not see a time far in the future.</summary>
    private static Task<DeletedRecordings> DeleteExpiredAsync(AppDbContext db, DateTime nowUtc, int days)
    {
        var clock = new TestClock();
        clock.Set(nowUtc);
        var options = Options.Create(new RecordingRetentionOptions { Days = days });
        return new RecordingCleaner(db, options, clock).DeleteExpiredAsync(CancellationToken.None);
    }

    private static async Task<(int Clips, int Photos)> CountRecordingsAsync(AppDbContext db, int examId) =>
        (
            await db.CameraClips.CountAsync(c => c.Attempt.ExaminationId == examId),
            await db.IdentityPhotos.CountAsync(p => p.Attempt.ExaminationId == examId)
        );
}
