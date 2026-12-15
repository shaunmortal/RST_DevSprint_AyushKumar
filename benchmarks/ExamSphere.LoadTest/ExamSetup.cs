using System.Security.Cryptography;

namespace ExamSphere.LoadTest;

/// <summary>What the scenarios run against: an examiner's session, the question set and the student accounts.</summary>
internal sealed record LoadTestFixture(
    string ExaminerToken,
    int SubjectId,
    IReadOnlyList<int> QuestionIds,
    IReadOnlyList<Account> Students
);

/// <summary>
/// Builds the test data through the public API, the way staff would: the admin creates an examiner and the students,
/// the examiner creates a subject, questions and exams. Every account gets a random password known only to this run,
/// and names carry a run id, so runs never collide.
/// </summary>
internal sealed class ExamSetup(ApiClient api, string runId)
{
    // The server hashes every new password (PBKDF2), which is CPU-bound: more parallel calls than cores only queue up.
    private const int ParallelUserCreations = 8;
    private const int OptionsPerQuestion = 4;
    private const int PasswordLength = 24;

    public async Task<LoadTestFixture> CreateAsync(LoadTestSettings settings, CancellationToken cancellationToken)
    {
        var adminToken = await api.LoginAsync(settings.AdminEmail, settings.AdminPassword, cancellationToken);
        var examiner = await CreateUserAsync(adminToken, "Examiner", 1, cancellationToken);
        var examinerToken = await api.LoginAsync(examiner.Email, examiner.Password, cancellationToken);

        var subject = await api.PostAsync<WithId>(
            "subjects",
            new { name = $"Load test {runId}", description = "Created by the load test." },
            examinerToken,
            cancellationToken
        );
        var questionIds = new List<int>(settings.Questions);
        for (var number = 1; number <= settings.Questions; number++)
        {
            questionIds.Add(await CreateQuestionAsync(subject.Id, number, examinerToken, cancellationToken));
        }

        var students = new Account[settings.Students];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, settings.Students),
            new ParallelOptions
            {
                MaxDegreeOfParallelism = ParallelUserCreations,
                CancellationToken = cancellationToken,
            },
            async (index, token) =>
                students[index] = await CreateUserAsync(adminToken, "Student", index + 1, token)
        );
        return new LoadTestFixture(examinerToken, subject.Id, questionIds, students);
    }

    /// <summary>Creates a published exam with every question and every student, open from a minute ago.</summary>
    public async Task<int> CreateExamAsync(
        LoadTestFixture fixture,
        string title,
        DateTimeOffset endAt,
        int? durationMinutes,
        CancellationToken cancellationToken
    )
    {
        var exam = new
        {
            title = $"{title} {runId}",
            subjectId = fixture.SubjectId,
            questionIds = fixture.QuestionIds,
            passingMarks = fixture.QuestionIds.Count / 2,
            startAt = DateTimeOffset.UtcNow.AddMinutes(-1),
            endAt,
            durationMinutes,
            studentIds = fixture.Students.Select(static student => student.Id),
            isPublished = true,
            requireCamera = false,
            wrongAnswerPenalty = 0,
            unansweredPenalty = 0,
        };
        var created = await api.PostAsync<ExamDetail>("exams", exam, fixture.ExaminerToken, cancellationToken);
        return created.Exam.Id;
    }

    private async Task<Account> CreateUserAsync(
        string adminToken,
        string role,
        int number,
        CancellationToken cancellationToken
    )
    {
        var email = $"{role.ToLowerInvariant()}{number}.{runId}@loadtest.test";
        var password = RandomNumberGenerator.GetHexString(PasswordLength);
        var user = await api.PostAsync<WithId>(
            "users",
            new { fullName = $"Load test {role} {number}", email, password, role },
            adminToken,
            cancellationToken
        );
        return new Account(user.Id, email, password);
    }

    private async Task<int> CreateQuestionAsync(
        int subjectId,
        int number,
        string examinerToken,
        CancellationToken cancellationToken
    )
    {
        var question = new
        {
            subjectId,
            text = $"Load test question {number}: which option is correct?",
            marks = 1,
            difficulty = "Easy",
            options = Enumerable.Range(1, OptionsPerQuestion).Select(static option => $"Option {option}"),
            correctOptionIndex = number % OptionsPerQuestion,
        };
        var created = await api.PostAsync<WithId>("questions", question, examinerToken, cancellationToken);
        return created.Id;
    }
}
