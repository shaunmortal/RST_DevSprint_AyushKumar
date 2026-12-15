using System.Net.Sockets;
using System.Text.Json;

namespace ExamSphere.LoadTest;

/// <summary>The API calls more than one step needs, named after what the user does.</summary>
internal static class ApiCalls
{
    public static async Task<string> LoginAsync(
        this ApiClient api,
        string email,
        string password,
        CancellationToken cancellationToken
    )
    {
        var login = await api.PostAsync<LoginResponse>(
            "auth/login",
            new { email, password },
            token: null,
            cancellationToken
        );
        return login.Token;
    }

    public static Task<Attempt> StartAttemptAsync(
        this ApiClient api,
        int examId,
        string token,
        CancellationToken cancellationToken
    ) => api.PostAsync<Attempt>($"student/exams/{examId}/attempt", body: null, token, cancellationToken);

    /// <summary>Saves one answer (the first option) in its own request, as the exam page does per click.</summary>
    public static Task SaveAnswerAsync(
        this ApiClient api,
        int attemptId,
        AttemptQuestion question,
        string token,
        CancellationToken cancellationToken
    )
    {
        var answer = new { questionId = question.QuestionId, selectedOptionId = question.Options[0].Id };
        return api.PutAsync(
            $"student/attempts/{attemptId}/answers",
            new { answers = new[] { answer } },
            token,
            cancellationToken
        );
    }

    /// <summary>An error status, a timeout or an odd body fails one student; cancelling stops the whole run.</summary>
    public static bool IsFailedCall(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or SocketException or InvalidDataException or JsonException
        || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested);
}
