using System.Diagnostics;

namespace ExamSphere.LoadTest;

/// <summary>A student who finished the exam: their own connection and their session token.</summary>
internal sealed record LoggedInStudent(HttpClient Connection, string Token);

/// <summary>The scenario's wall time, and per student who finished, how to reach them again.</summary>
internal sealed record SessionOutcome(TimeSpan WallTime, IReadOnlyList<LoggedInStudent> Finished, int FailedStudents);

/// <summary>
/// The measured scenario: every student takes the exam at the same moment, with no think time. Each one logs in,
/// lists their exams, starts the attempt, saves every answer in its own request (as the exam page does after each
/// click) and submits.
/// </summary>
internal sealed class ExamSessionScenario(ApiClient api)
{
    private const int MaxPrintedFailures = 5;
    private int _failures;

    public async Task<SessionOutcome> RunAsync(
        IReadOnlyList<Account> students,
        IReadOnlyList<HttpClient> connections,
        int examId,
        CancellationToken cancellationToken
    )
    {
        var startedAt = Stopwatch.GetTimestamp();
        var results = await Task.WhenAll(
            students.Zip(
                connections,
                (student, connection) => TakeExamAsync(student, connection, examId, cancellationToken)
            )
        );
        LoggedInStudent[] finished = [.. results.OfType<LoggedInStudent>()];
        return new SessionOutcome(Stopwatch.GetElapsedTime(startedAt), finished, students.Count - finished.Length);
    }

    /// <returns>The student, or null when a step failed (the recorder has the status code).</returns>
    private async Task<LoggedInStudent?> TakeExamAsync(
        Account student,
        HttpClient connection,
        int examId,
        CancellationToken cancellationToken
    )
    {
        var studentApi = api.WithConnection(connection);
        try
        {
            var token = await studentApi.LoginAsync(student.Email, student.Password, cancellationToken);
            var exams = await studentApi.GetAsync<StudentExam[]>("student/exams", token, cancellationToken);
            if (!exams.Any(exam => exam.ExamId == examId))
            {
                throw new InvalidDataException($"Exam {examId} is missing from the exam list of {student}.");
            }

            var attempt = await studentApi.StartAttemptAsync(examId, token, cancellationToken);
            foreach (var question in attempt.Questions)
            {
                await studentApi.SaveAnswerAsync(attempt.AttemptId, question, token, cancellationToken);
            }
            await studentApi.PostAsync($"student/attempts/{attempt.AttemptId}/submit", token, cancellationToken);
            return new LoggedInStudent(connection, token);
        }
        catch (Exception exception) when (ApiCalls.IsFailedCall(exception, cancellationToken))
        {
            if (Interlocked.Increment(ref _failures) <= MaxPrintedFailures)
            {
                await Console.Error.WriteLineAsync($"{student}: {exception.Message}");
            }
            return null;
        }
    }
}
