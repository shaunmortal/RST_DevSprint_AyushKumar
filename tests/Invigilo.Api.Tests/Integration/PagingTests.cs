using System.Globalization;
using System.Net;
using System.Net.Http.Json;

using Invigilo.Api.Data;
using Invigilo.Api.Dtos;
using Invigilo.Api.Models;
using Invigilo.Api.Services;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Invigilo.Api.Tests.Integration;

/// <summary>Pages of the long lists: ?page= and ?pageSize= with the total in the X-Total-Count header.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class PagingTests(ApiFactory api) : IntegrationTest(api)
{
    private const string TotalCountHeader = "X-Total-Count";

    [DatabaseFact]
    public async Task SecondPage_HasTheNextRows_AndTheTotalOfAllPages()
    {
        // Arrange
        var admin = await AdminAsync();
        var marker = NewMarker();
        var ids = await AddUsersAsync(["Asha", "Bina", "Charu", "Divya", "Esha"], marker);

        // Act
        var (users, total) = await GetListAsync<UserDto>(admin, $"api/users?search={marker}&page=2&pageSize=2");

        // Assert
        Assert.Equal([ids[2], ids[3]], users.Select(user => user.Id));
        Assert.Equal(5, total);
    }

    [DatabaseFact]
    public async Task Filters_ApplyToThePage_AndToTheTotal()
    {
        // Arrange
        var examiner = await NewUserAsync(UserRole.Examiner);
        var subjectId = await AddSubjectAsync();
        await AddQuestionsAsync(examiner, subjectId, count: 4, Difficulty.Easy);
        var hardIds = await AddQuestionsAsync(examiner, subjectId, count: 3, Difficulty.Hard);

        // Act
        var (questions, total) = await GetListAsync<QuestionDto>(
            examiner,
            $"api/questions?subjectId={subjectId}&difficulty=Hard&page=2&pageSize=2"
        );

        // Assert
        Assert.Equal([hardIds[2]], questions.Select(question => question.Id));
        Assert.Equal(3, total);
    }

    [DatabaseFact]
    public async Task Pages_ShowEveryRowOnce_WhenTheSortKeyRepeats()
    {
        // Arrange: seven students with the same name, and seven questions created at the same time.
        var admin = await AdminAsync();
        var marker = NewMarker();
        var userIds = await AddUsersAsync([.. Enumerable.Repeat("Same Name", 7)], marker);
        var examiner = await NewUserAsync(UserRole.Examiner);
        var questionIds = await AddQuestionsAsync(examiner, await AddSubjectAsync(), count: 7);

        // Act
        var pagedUserIds = new List<int>();
        var pagedQuestionIds = new List<int>();
        foreach (var page in new[] { 1, 2, 3 })
        {
            var users = await GetListAsync<UserDto>(admin, $"api/users?search={marker}&page={page}&pageSize=3");
            pagedUserIds.AddRange(users.Items.Select(user => user.Id));
            var questions = await GetListAsync<QuestionDto>(examiner, $"api/questions?page={page}&pageSize=3");
            pagedQuestionIds.AddRange(questions.Items.Select(question => question.Id));
        }

        // Assert
        Assert.Equal(userIds, pagedUserIds);
        Assert.Equal(questionIds, pagedQuestionIds);
    }

    [DatabaseFact]
    public async Task PagingValuesOutOfRange_AreRefused_OnEveryList()
    {
        // Arrange: the last page number is one past the largest whose offset still fits in an int.
        var admin = await AdminAsync();
        string[] lists = ["users", "questions", "results", "monitoring/logs"];
        string[] invalid = ["page=0", "page=10737419", "page=two", "pageSize=0", "pageSize=201"];

        foreach (var list in lists)
        {
            foreach (var query in invalid)
            {
                // Act
                using var response = await admin.Client.GetAsync($"api/{list}?{query}");

                // Assert
                Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{list}?{query}: {response.StatusCode}");
            }
        }
    }

    [DatabaseFact]
    public async Task APagePastTheEnd_IsEmpty_AndStillHasTheTotal()
    {
        // Arrange
        var admin = await AdminAsync();
        var marker = NewMarker();
        await AddUsersAsync(["Asha", "Bina"], marker);

        // Act
        var (users, total) = await GetListAsync<UserDto>(
            admin,
            $"api/users?search={marker}&page=10737418&pageSize=200"
        );

        // Assert
        Assert.Empty(users);
        Assert.Equal(2, total);
    }

    [DatabaseFact]
    public async Task AnExaminersTotal_CountsOnlyTheirOwnRows()
    {
        // Arrange: two examiners have questions in the same subject.
        var examiner = await NewUserAsync(UserRole.Examiner);
        var colleague = await NewUserAsync(UserRole.Examiner);
        var subjectId = await AddSubjectAsync();
        await AddQuestionsAsync(examiner, subjectId, count: 2);
        await AddQuestionsAsync(colleague, subjectId, count: 3);
        var url = $"api/questions?subjectId={subjectId}&pageSize=1";

        // Act
        var own = await GetListAsync<QuestionDto>(examiner, url);
        var all = await GetListAsync<QuestionDto>(await AdminAsync(), url);

        // Assert
        Assert.Equal(2, own.Total);
        Assert.Equal(5, all.Total);
    }

    [DatabaseFact]
    public async Task ResultsAndEventsOfAnotherExaminersExam_AreNeitherShownNorCounted()
    {
        // Arrange: one result and at least one event in an exam of the demo examiner.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        using var submitted = await SubmitAsync(student, attempt.AttemptId);
        await AddLogsAsync(attempt.AttemptId, count: 1);
        var owner = await ExaminerAsync();
        var colleague = await NewUserAsync(UserRole.Examiner);
        var resultsUrl = "api/results?page=1";
        var logsUrl = $"api/monitoring/logs?attemptId={attempt.AttemptId}&page=1";

        // Act
        var ownerResults = await GetListAsync<ResultDto>(owner, resultsUrl);
        var ownerLogs = await GetListAsync<ActivityLogDto>(owner, logsUrl);
        var colleagueResults = await GetListAsync<ResultDto>(colleague, resultsUrl);
        var colleagueLogs = await GetListAsync<ActivityLogDto>(colleague, logsUrl);

        // Assert
        Assert.Contains(attempt.AttemptId, ownerResults.Items.Select(result => result.AttemptId));
        Assert.True(ownerLogs.Total > 0);
        Assert.Empty(colleagueResults.Items);
        Assert.Equal(0, colleagueResults.Total);
        Assert.Empty(colleagueLogs.Items);
        Assert.Equal(0, colleagueLogs.Total);
    }

    [DatabaseFact]
    public async Task WithoutPagingParameters_TheWholeListIsReturned_AndAPageHoldsFiftyRowsByDefault()
    {
        // Arrange
        var examiner = await NewUserAsync(UserRole.Examiner);
        await AddQuestionsAsync(examiner, await AddSubjectAsync(), count: 51);

        // Act
        var whole = await GetListAsync<QuestionDto>(examiner, "api/questions");
        var firstPage = await GetListAsync<QuestionDto>(examiner, "api/questions?page=1");

        // Assert
        Assert.Equal(51, whole.Items.Count);
        Assert.Null(whole.Total);
        Assert.Equal(50, firstPage.Items.Count);
        Assert.Equal(51, firstPage.Total);
    }

    [DatabaseFact]
    public async Task Results_ArePaged_WhenTheWholeClassWasSubmittedAtTheSameTime()
    {
        // Arrange
        var students = new[] { await StudentAsync(1), await StudentAsync(2), await NewUserAsync(UserRole.Student) };
        var exam = await CreateExamAsync(students);
        Clock.Set(At("10:10"));
        foreach (var student in students)
        {
            var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
            using var submitted = await SubmitAsync(student, attempt.AttemptId);
            Assert.True(submitted.IsSuccessStatusCode);
        }
        var examiner = await ExaminerAsync();
        var whole = await ExamResultsAsync(exam.Id);

        // Act
        var first = await GetListAsync<ResultDto>(examiner, $"api/results?examId={exam.Id}&page=1&pageSize=2");
        var second = await GetListAsync<ResultDto>(examiner, $"api/results?examId={exam.Id}&page=2&pageSize=2");

        // Assert
        Assert.Equal(whole, [.. first.Items, .. second.Items]);
        Assert.Equal(3, whole.Count);
        Assert.Equal(3, second.Total);
    }

    [DatabaseFact]
    public async Task ActivityLog_PagesReachEventsOlderThanTheLatestThousand()
    {
        // Arrange: 1003 events in the same second.
        var student = await StudentAsync(1);
        var exam = await CreateExamAsync([student]);
        Clock.Set(At("10:10"));
        var attempt = await StartAttemptAsync(student, exam.Id).ReadAsync<AttemptDto>();
        var logIds = await AddLogsAsync(attempt.AttemptId, count: 1003);
        var examiner = await ExaminerAsync();

        // Act
        var latest = await GetListAsync<ActivityLogDto>(examiner, $"api/monitoring/logs?examId={exam.Id}");
        var lastPage = await GetListAsync<ActivityLogDto>(
            examiner,
            $"api/monitoring/logs?examId={exam.Id}&page=6&pageSize=200"
        );

        // Assert
        Assert.Equal(1000, latest.Items.Count);
        Assert.Null(latest.Total);
        Assert.Equal([logIds[2], logIds[1], logIds[0]], lastPage.Items.Select(log => log.Id));
        Assert.Equal(1003, lastPage.Total);
    }

    [DatabaseFact]
    public async Task TheBrowserMayReadTheTotal()
    {
        // Arrange
        var admin = await AdminAsync();
        var origin = Api.Services.GetRequiredService<IConfiguration>()["FRONTEND_ORIGIN"] ?? "http://localhost:5173";
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/users?page=1");
        request.Headers.Add("Origin", origin);

        // Act
        using var response = await admin.Client.SendAsync(request);

        // Assert
        Assert.Contains(TotalCountHeader, string.Join(',', response.Headers.GetValues("Access-Control-Expose-Headers")));
    }

    /// <summary>The rows of a list response and, when the API sent it, the total from the header.</summary>
    private static async Task<(List<T> Items, int? Total)> GetListAsync<T>(LoggedInUser user, string url)
    {
        using var response = await user.Client.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var items = await response.Content.ReadFromJsonAsync<List<T>>(ApiJson.Options);
        Assert.NotNull(items);
        int? total = response.Headers.TryGetValues(TotalCountHeader, out var values)
            ? int.Parse(values.Single(), CultureInfo.InvariantCulture)
            : null;
        return (items, total);
    }

    /// <summary>Text that only the rows of one test contain, to search for them.</summary>
    private static string NewMarker() => $"{Guid.NewGuid():N}";

    /// <summary>Students saved without the API, which would hash a password for each one.</summary>
    private async Task<List<int>> AddUsersAsync(IReadOnlyList<string> names, string marker)
    {
        var users = names
            .Select(
                (name, index) =>
                    new User
                    {
                        FullName = name,
                        Email = $"{index}-{marker}@invigilo.test",
                        PasswordHash = "not a login",
                        Role = UserRole.Student,
                        CreatedAtUtc = At("08:00"),
                    }
            )
            .ToList();
        await SaveAsync(users);
        return users.ConvertAll(user => user.Id);
    }

    private async Task<int> AddSubjectAsync()
    {
        var examiner = await ExaminerAsync();
        var subject = await examiner
            .Client.PostAsJsonAsync("api/subjects", new SubjectRequest($"Subject {NewMarker()}", null))
            .ReadAsync<SubjectDto>();
        return subject.Id;
    }

    /// <summary>Questions created at the same time, as a CSV import does.</summary>
    private async Task<List<int>> AddQuestionsAsync(
        LoggedInUser examiner,
        int subjectId,
        int count,
        Difficulty difficulty = Difficulty.Easy
    )
    {
        var request = new QuestionRequest(subjectId, "Which one?", 1, difficulty, ["A", "B", "C", "D"], 0);
        var questions = Enumerable
            .Range(0, count)
            .Select(_ => QuestionService.NewQuestion(request, examiner.Id, At("08:00")))
            .ToList();
        await SaveAsync(questions);
        return [.. questions.Select(question => question.Id).Order()];
    }

    private async Task<List<long>> AddLogsAsync(int attemptId, int count)
    {
        var logs = Enumerable
            .Range(0, count)
            .Select(_ => new ExamActivityLog
            {
                AttemptId = attemptId,
                EventType = ActivityType.TabHidden,
                RecordedAtUtc = At("10:20"),
            })
            .ToList();
        await SaveAsync(logs);
        return [.. logs.Select(log => log.Id).Order()];
    }

    private async Task SaveAsync<T>(IEnumerable<T> rows)
        where T : class
    {
        await using var scope = Api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Set<T>().AddRange(rows);
        await db.SaveChangesAsync();
    }
}
