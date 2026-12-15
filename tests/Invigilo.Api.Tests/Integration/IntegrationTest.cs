using System.Globalization;
using System.Net.Http.Json;

using Invigilo.Api.Dtos;
using Invigilo.Api.Models;

namespace Invigilo.Api.Tests.Integration;

/// <summary>
/// Shared steps for the integration tests. Each test creates its own exam through the API,
/// open from 10:00 to 11:00 on a fixed test day (the date itself does not matter).
/// </summary>
public abstract class IntegrationTest(ApiFactory api)
{
    protected const int PassingMarks = 4;

    // Demo accounts created by DbSeeder (also listed in the README).
    protected const string ExaminerEmail = "examiner@invigilo.test";
    private const string ExaminerPassword = "Examiner@123";
    private const string StudentPassword = "Student@123";
    private const string AdminEmail = "admin@invigilo.test";
    private const string AdminPassword = "Admin@123";

    /// <summary>The password of every account made by <see cref="NewUserAsync"/>.</summary>
    protected const string NewUserPassword = "NewUser@123";

    private static readonly DateTime ExamDay = new(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc);

    protected ApiFactory Api => api;

    protected TestClock Clock => api.Clock;

    /// <summary>A time of day on the exam day, in UTC, e.g. At("10:40").</summary>
    protected static DateTime At(string time) => ExamDay + TimeSpan.Parse(time, CultureInfo.InvariantCulture);

    protected Task<LoggedInUser> AdminAsync() => api.LoginAsync(AdminEmail, AdminPassword);

    protected Task<LoggedInUser> ExaminerAsync() => api.LoginAsync(ExaminerEmail, ExaminerPassword);

    protected Task<LoggedInUser> StudentAsync(int number) =>
        api.LoginAsync($"student{number}@invigilo.test", StudentPassword);

    /// <summary>The admin creates a new account with this role, and it logs in.</summary>
    protected async Task<LoggedInUser> NewUserAsync(UserRole role)
    {
        var email = $"new-{Guid.NewGuid():N}@invigilo.test";
        var admin = (await AdminAsync()).Client;
        await admin
            .PostAsJsonAsync("api/users", new CreateUserRequest($"New {role}", email, NewUserPassword, role), ApiJson.Options)
            .ReadAsync<UserDto>();
        return await api.LoginAsync(email, NewUserPassword);
    }

    /// <summary>
    /// The examiner creates and publishes, at 09:00, an exam open from 10:00 to 11:00 with three new
    /// questions worth 2, 3 and 5 marks (10 in total, <see cref="PassingMarks"/> to pass).
    /// </summary>
    protected async Task<TestExam> CreateExamAsync(
        IReadOnlyList<LoggedInUser> students,
        int? durationMinutes = null,
        int wrongAnswerPenalty = 0,
        int unansweredPenalty = 0,
        bool requireCamera = false
    )
    {
        var examiner = (await ExaminerAsync()).Client;
        Clock.Set(At("09:00"));

        var subject = await examiner
            .PostAsJsonAsync("api/subjects", new SubjectRequest($"Subject {Guid.NewGuid():N}", null))
            .ReadAsync<SubjectDto>();
        var twoMarks = await CreateQuestionAsync(examiner, subject.Id, marks: 2);
        var threeMarks = await CreateQuestionAsync(examiner, subject.Id, marks: 3);
        var fiveMarks = await CreateQuestionAsync(examiner, subject.Id, marks: 5);

        var request = new ExamRequest(
            Title: "Integration test exam",
            Description: null,
            SubjectId: subject.Id,
            QuestionIds: [twoMarks.Id, threeMarks.Id, fiveMarks.Id],
            PassingMarks: PassingMarks,
            StartAt: At("10:00"),
            EndAt: At("11:00"),
            DurationMinutes: durationMinutes,
            StudentIds: [.. students.Select(student => student.Id)],
            IsPublished: true,
            RequireCamera: requireCamera,
            WrongAnswerPenalty: wrongAnswerPenalty,
            UnansweredPenalty: unansweredPenalty,
            ShuffleQuestions: false,
            ShuffleOptions: false,
            // Only an admin names the owner; an examiner always owns the exams they create.
            ExaminerId: null
        );
        var exam = await examiner.PostAsJsonAsync("api/exams", request).ReadAsync<ExamDetailDto>();
        return new TestExam(exam.Exam.Id, twoMarks, threeMarks, fiveMarks);
    }

    protected static Task<HttpResponseMessage> StartAttemptAsync(LoggedInUser student, int examId) =>
        student.Client.PostAsync($"api/student/exams/{examId}/attempt", content: null);

    protected static Task<HttpResponseMessage> SaveAnswersAsync(
        LoggedInUser student,
        int attemptId,
        params AnswerItem[] answers
    ) => student.Client.PutAsJsonAsync($"api/student/attempts/{attemptId}/answers", new SaveAnswersRequest(answers));

    protected static Task<HttpResponseMessage> SubmitAsync(LoggedInUser student, int attemptId) =>
        student.Client.PostAsync($"api/student/attempts/{attemptId}/submit", content: null);

    /// <summary>The results of one exam, as its examiner sees them.</summary>
    protected async Task<List<ResultDto>> ExamResultsAsync(int examId)
    {
        var examiner = await ExaminerAsync();
        return await examiner.Client.GetAsync($"api/results?examId={examId}").ReadAsync<List<ResultDto>>();
    }

    private static async Task<TestQuestion> CreateQuestionAsync(HttpClient examiner, int subjectId, int marks)
    {
        var request = new QuestionRequest(
            subjectId,
            $"A question worth {marks} marks",
            marks,
            Difficulty.Easy,
            ["A", "B", "C", "D"],
            CorrectOptionIndex: 0
        );
        var question = await examiner
            .PostAsJsonAsync("api/questions", request, ApiJson.Options)
            .ReadAsync<QuestionDto>();
        return new TestQuestion(
            question.Id,
            question.Options.Single(option => option.IsCorrect).Id,
            question.Options.First(option => !option.IsCorrect).Id
        );
    }
}

/// <summary>An exam made by <see cref="IntegrationTest"/>, with its questions named by their marks.</summary>
public sealed record TestExam(int Id, TestQuestion TwoMarks, TestQuestion ThreeMarks, TestQuestion FiveMarks);

/// <summary>A question of a <see cref="TestExam"/> with ready-made right and wrong answers.</summary>
public sealed record TestQuestion(int Id, int CorrectOptionId, int WrongOptionId)
{
    public AnswerItem Correct => new() { QuestionId = Id, SelectedOptionId = CorrectOptionId };

    public AnswerItem Wrong => new() { QuestionId = Id, SelectedOptionId = WrongOptionId };
}
