using System.Diagnostics;

namespace ExamSphere.LoadTest;

/// <summary>The scenario's wall time, and each student's token (null when that student's journey failed).</summary>
internal sealed record SessionOutcome(TimeSpan WallTime, IReadOnlyList<string?> Tokens)
{
    public int FailedStudents => Tokens.Count(static token => token is null);
}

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
        int examId,
        CancellationToken cancellationToken
    )
    {
        var startedAt = Stopwatch.GetTimestamp();
        var tokens = await Task.WhenAll(students.Select(student => TakeExamAsync(student, examId, cancellationToken)));
        return new SessionOutcome(Stopwatch.GetElapsedTime(startedAt), tokens);
    }

    /// <returns>The student's token, or null when a step failed (the recorder has the status code).</returns>
    private async Task<string?> TakeExamAsync(Account student, int examId, CancellationToken cancellationToken)
    {
        try
        {
            var token = await api.LoginAsync(student.Email, student.Password, cancellationToken);
            var exams = await api.GetAsync<StudentExam[]>("student/exams", token, cancellationToken);
            if (!exams.Any(exam => exam.ExamId == examId))
            {
                throw new InvalidDataException($"Exam {examId} is missing from the exam list of {student}.");
            }

            var attempt = await api.StartAttemptAsync(examId, token, cancellationToken);
            foreach (var question in attempt.Questions)
            {
                await api.SaveAnswerAsync(attempt.AttemptId, question, token, cancellationToken);
            }
            await api.PostAsync($"student/attempts/{attempt.AttemptId}/submit", token, cancellationToken);
            return token;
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
