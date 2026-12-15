namespace ExamSphere.LoadTest;

/// <summary>
/// How many attempts were open when the exam closed, and how long after the close the first and the last of them had
/// a result. A null time means it did not happen before the scenario gave up.
/// </summary>
internal sealed record AutoSubmitOutcome(
    int OpenAttempts,
    int GradedAttempts,
    TimeSpan? FirstGraded,
    TimeSpan? AllGraded
);

/// <summary>
/// Second scenario: every student starts an attempt in a second exam, saves a few answers and never submits. When the
/// exam window closes, the API's background auto-submit service has to grade them all; the examiner's results list is
/// polled to see when it is done.
/// </summary>
internal sealed class AutoSubmitScenario(ApiClient api, ExamSetup setup)
{
    // Enough for every student to start and save answers before the close, even at 500 students on a laptop.
    private static readonly TimeSpan TimeUntilClose = TimeSpan.FromSeconds(45);

    // The service checks every 5 seconds; two minutes means something is stuck.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);
    private const int AnswersBeforeClose = 3;
    private const string AutoSubmitted = "AutoSubmitted";

    public async Task<AutoSubmitOutcome> RunAsync(
        LoadTestFixture fixture,
        IReadOnlyList<LoggedInStudent> students,
        CancellationToken cancellationToken
    )
    {
        var closesAt = DateTimeOffset.UtcNow + TimeUntilClose;
        var examId = await setup.CreateExamAsync(
            fixture,
            "Load test auto-submit",
            closesAt,
            durationMinutes: null,
            cancellationToken
        );
        await Task.WhenAll(students.Select(student => LeaveAttemptOpenAsync(examId, student, cancellationToken)));

        var untilClose = closesAt - DateTimeOffset.UtcNow;
        if (untilClose > TimeSpan.Zero)
        {
            await Task.Delay(untilClose, cancellationToken);
        }
        // Nobody submits in this exam, so every attempt the server holds was still open at the close.
        var exam = await api.GetAsync<ExamDetail>($"exams/{examId}", fixture.ExaminerToken, cancellationToken);
        var openAttempts = exam.Exam.AttemptCount;

        TimeSpan? firstGraded = null;
        var graded = 0;
        while (DateTimeOffset.UtcNow - closesAt < GiveUpAfter)
        {
            var results = await api.GetAsync<ExamResult[]>(
                $"results?examId={examId}",
                fixture.ExaminerToken,
                cancellationToken
            );
            graded = results.Count(static result => result.Status == AutoSubmitted);
            var sinceClose = DateTimeOffset.UtcNow - closesAt;
            firstGraded ??= graded > 0 ? sinceClose : null;
            if (graded >= openAttempts)
            {
                return new AutoSubmitOutcome(openAttempts, graded, firstGraded, sinceClose);
            }
            await Task.Delay(PollInterval, cancellationToken);
        }
        return new AutoSubmitOutcome(openAttempts, graded, firstGraded, AllGraded: null);
    }

    private async Task LeaveAttemptOpenAsync(int examId, LoggedInStudent student, CancellationToken cancellationToken)
    {
        var studentApi = api.WithConnection(student.Connection);
        try
        {
            var attempt = await studentApi.StartAttemptAsync(examId, student.Token, cancellationToken);
            foreach (var question in attempt.Questions.Take(AnswersBeforeClose))
            {
                await studentApi.SaveAnswerAsync(attempt.AttemptId, question, student.Token, cancellationToken);
            }
        }
        catch (Exception exception) when (ApiCalls.IsFailedCall(exception, cancellationToken))
        {
            await Console.Error.WriteLineAsync($"Could not leave an attempt open: {exception.Message}");
        }
    }
}
