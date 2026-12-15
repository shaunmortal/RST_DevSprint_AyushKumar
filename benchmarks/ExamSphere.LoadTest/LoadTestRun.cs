using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;

namespace ExamSphere.LoadTest;

/// <summary>
/// One full run: set up the data, run the exam session scenario, then the auto-submit scenario. Each step appends its
/// section to the Markdown report on stdout; progress goes to stderr.
/// </summary>
internal static class LoadTestRun
{
    private const int RunIdLength = 6;
    private const int SessionExamDurationMinutes = 60;
    private static readonly TimeSpan SessionExamOpenFor = TimeSpan.FromHours(2);

    /// <returns>Whether every student submitted, and then had their open attempt auto-submitted.</returns>
    public static async Task<bool> RunAsync(
        LoadTestSettings settings,
        HttpClient http,
        TextWriter report,
        CancellationToken cancellationToken
    )
    {
        var runId = RandomNumberGenerator.GetHexString(RunIdLength, lowercase: true);
        var startedAt = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        await report.WriteLineAsync($"## {settings.Students} students, {settings.Questions} questions each\n");
        await report.WriteLineAsync($"Run `{runId}` against {settings.BaseUrl}, started {startedAt} UTC.\n");

        var (fixture, examId) = await SetUpAsync(settings, http, runId, report, cancellationToken);
        using var connections = await StudentConnections.OpenAsync(
            settings.ApiUrl,
            settings.Students,
            cancellationToken
        );
        var session = await RunSessionAsync(http, fixture, connections, examId, report, cancellationToken);
        var allSubmitted = await RunAutoSubmitAsync(http, runId, fixture, session.Finished, report, cancellationToken);
        return session.FailedStudents == 0 && allSubmitted;
    }

    private static async Task<(LoadTestFixture Fixture, int ExamId)> SetUpAsync(
        LoadTestSettings settings,
        HttpClient http,
        string runId,
        TextWriter report,
        CancellationToken cancellationToken
    )
    {
        await Progress($"Run {runId}: creating {settings.Questions} questions and {settings.Students} students");
        var recorder = new LatencyRecorder();
        var setup = new ExamSetup(new ApiClient(http, recorder), runId);
        var startedAt = Stopwatch.GetTimestamp();
        var fixture = await setup.CreateAsync(settings, cancellationToken);
        var examId = await setup.CreateExamAsync(
            fixture,
            "Load test exam",
            DateTimeOffset.UtcNow + SessionExamOpenFor,
            SessionExamDurationMinutes,
            cancellationToken
        );
        var elapsed = Stopwatch.GetElapsedTime(startedAt);

        await report.WriteLineAsync($"### Setup (not part of the measurement): {Seconds(elapsed)}\n");
        await report.WriteLineAsync(recorder.LatencyTable(elapsed));
        return (fixture, examId);
    }

    private static async Task<SessionOutcome> RunSessionAsync(
        HttpClient http,
        LoadTestFixture fixture,
        StudentConnections connections,
        int examId,
        TextWriter report,
        CancellationToken cancellationToken
    )
    {
        var students = fixture.Students.Count;
        await Progress($"{students} students take the exam at the same time");
        var recorder = new LatencyRecorder();
        var scenario = new ExamSessionScenario(new ApiClient(http, recorder));
        var session = await scenario.RunAsync(fixture.Students, connections.Clients, examId, cancellationToken);

        var submitted = students - session.FailedStudents;
        await report.WriteLineAsync($"### Exam session: {students} students at once\n");
        await report.WriteLineAsync($"Wall time {Seconds(session.WallTime)}; {submitted} of {students} submitted.\n");
        await report.WriteLineAsync(recorder.LatencyTable(session.WallTime));
        await report.WriteLineAsync(recorder.OutcomeTable());
        return session;
    }

    private static async Task<bool> RunAutoSubmitAsync(
        HttpClient http,
        string runId,
        LoadTestFixture fixture,
        IReadOnlyList<LoggedInStudent> students,
        TextWriter report,
        CancellationToken cancellationToken
    )
    {
        await Progress($"{students.Count} students leave an attempt open in a second exam until it closes");
        var api = new ApiClient(http, new LatencyRecorder());
        var scenario = new AutoSubmitScenario(api, new ExamSetup(api, runId));
        var outcome = await scenario.RunAsync(fixture, students, cancellationToken);

        await report.WriteLineAsync("### Auto-submit after the exam closes\n");
        await report.WriteLineAsync("| Open at the close | Auto-submitted | First result after | All results after |");
        await report.WriteLineAsync("| ---: | ---: | ---: | ---: |");
        var (first, all) = (Seconds(outcome.FirstGraded), Seconds(outcome.AllGraded));
        await report.WriteLineAsync($"| {outcome.OpenAttempts} | {outcome.GradedAttempts} | {first} | {all} |\n");
        return outcome.OpenAttempts == students.Count && outcome.AllGraded is not null;
    }

    private static string Seconds(TimeSpan? time) =>
        time is { } value ? value.TotalSeconds.ToString("0.0 s", CultureInfo.InvariantCulture) : "not reached";

    private static Task Progress(string message) => Console.Error.WriteLineAsync(message);
}
