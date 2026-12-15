namespace ExamSphere.LoadTest;

// Only the response fields the load test reads; the API sends more.

internal sealed record LoginResponse(string Token);

/// <summary>Any response object of which only the id is needed.</summary>
internal sealed record WithId(int Id);

internal sealed record ExamDetail(ExamSummary Exam);

internal sealed record ExamSummary(int Id, int AttemptCount);

internal sealed record StudentExam(int ExamId);

internal sealed record Attempt(int AttemptId, IReadOnlyList<AttemptQuestion> Questions);

internal sealed record AttemptQuestion(int QuestionId, IReadOnlyList<WithId> Options);

internal sealed record ExamResult(int AttemptId, string Status);

/// <summary>An account made by the run. Its random password is never printed.</summary>
internal sealed record Account(int Id, string Email, string Password)
{
    public override string ToString() => Email;
}
