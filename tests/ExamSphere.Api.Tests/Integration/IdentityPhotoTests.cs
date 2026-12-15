using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using ExamSphere.Api.Dtos;
using ExamSphere.Api.Models;

namespace ExamSphere.Api.Tests.Integration;

[Collection(ApiTestGroup.Name)]
public sealed class IdentityPhotoTests(ApiFactory api) : IntegrationTest(api)
{
    // The JPEG signature followed by a few bytes; the server checks the signature, not the whole image.
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [DatabaseFact]
    public async Task CameraExam_StoresTheThreePhotosOnce_AndShowsThemToItsExaminer()
    {
        // Arrange
        var student = await StudentAsync(1);
        var examiner = await ExaminerAsync();
        var exam = await CreateExamAsync([student], requireCamera: true);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();

        // Act
        var uploaded = await UploadAsync(student, attempt.AttemptId, Jpeg).ReadAsync<List<IdentityPhotoDto>>();
        using var again = await UploadAsync(student, attempt.AttemptId, Jpeg);
        var resumed = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        var listed = await examiner
            .Client.GetAsync($"api/monitoring/attempts/{attempt.AttemptId}/identity-photos")
            .ReadAsync<List<IdentityPhotoDto>>();
        using var image = await examiner.Client.GetAsync(
            $"api/monitoring/attempts/{attempt.AttemptId}/identity-photos/left"
        );
        var monitor = await examiner
            .Client.GetAsync($"api/monitoring/exams/{exam.Id}")
            .ReadAsync<List<StudentMonitorDto>>();

        // Assert
        Assert.False(attempt.IdentityPhotosTaken);
        Assert.Equal([IdentityPose.Centre, IdentityPose.Left, IdentityPose.Right], uploaded.Select(p => p.Pose));
        Assert.All(uploaded, photo => Assert.Equal(Jpeg.Length, photo.SizeBytes));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.True(resumed.IdentityPhotosTaken);
        Assert.Equal(uploaded, listed);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Jpeg, await image.Content.ReadAsByteArrayAsync());
        Assert.Equal(3, monitor.Single(row => row.StudentId == student.Id).IdentityPhotoCount);
    }

    [DatabaseFact]
    public async Task ExamWithoutTheCamera_RefusesIdentityPhotos()
    {
        // Arrange
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();

        // Act
        using var response = await UploadAsync(student, attempt.AttemptId, Jpeg);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [DatabaseFact]
    public async Task PhotoThatIsNotAJpeg_IsRefused_AndNothingIsStored()
    {
        // Arrange
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], requireCamera: true);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();

        // Act: the right photo is a PNG, then the student sends three JPEG photos.
        using var refused = await UploadAsync(student, attempt.AttemptId, Jpeg, right: Png);
        using var accepted = await UploadAsync(student, attempt.AttemptId, Jpeg);

        // Assert
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
    }

    [DatabaseFact]
    public async Task AnotherExaminer_CannotSeeThePhotos()
    {
        // Arrange: the demo examiner's camera exam, and a second examiner added by the admin.
        var otherEmail = $"examiner-{Guid.NewGuid():N}@examsphere.test";
        const string otherPassword = "Examiner3@123";
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student], requireCamera: true);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        await UploadAsync(student, attempt.AttemptId, Jpeg).ReadAsync<List<IdentityPhotoDto>>();
        var admin = await AdminAsync();
        await admin
            .Client.PostAsJsonAsync(
                "api/users",
                new CreateUserRequest("Third Examiner", otherEmail, otherPassword, UserRole.Examiner),
                ApiJson.Options
            )
            .ReadAsync<UserDto>();
        var otherExaminer = await Api.LoginAsync(otherEmail, otherPassword);

        // Act
        using var list = await otherExaminer.Client.GetAsync(
            $"api/monitoring/attempts/{attempt.AttemptId}/identity-photos"
        );
        using var image = await otherExaminer.Client.GetAsync(
            $"api/monitoring/attempts/{attempt.AttemptId}/identity-photos/centre"
        );

        // Assert: 404, so the other examiner cannot even tell that the attempt exists.
        Assert.Equal(HttpStatusCode.NotFound, list.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, image.StatusCode);
    }

    /// <summary>Sends three photos like the pre-exam check; <paramref name="right"/> replaces the right one.</summary>
    private static Task<HttpResponseMessage> UploadAsync(
        LoggedInUser student,
        int attemptId,
        byte[] photo,
        byte[]? right = null
    )
    {
        var form = new MultipartFormDataContent
        {
            { Image(photo), "centre", "centre.jpg" },
            { Image(photo), "left", "left.jpg" },
            { Image(right ?? photo), "right", "right.jpg" },
        };
        return student.Client.PostAsync($"api/student/attempts/{attemptId}/identity-photos", form);
    }

    private static ByteArrayContent Image(byte[] data)
    {
        var content = new ByteArrayContent(data);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return content;
    }
}
