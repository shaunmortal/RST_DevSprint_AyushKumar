using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;

namespace ExamSphere.LoadTest;

/// <summary>
/// Sends JSON requests to <c>/api</c> and records each call's latency and outcome once. Calls are grouped by route,
/// with numeric ids replaced by {id}, so the answer saves of all students are measured as one endpoint.
/// </summary>
internal sealed class ApiClient(HttpClient http, LatencyRecorder recorder)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The same recorder over another connection, e.g. one student's own.</summary>
    public ApiClient WithConnection(HttpClient connection) => new(connection, recorder);

    public async Task<T> GetAsync<T>(string path, string token, CancellationToken cancellationToken) =>
        Read<T>(await SendAsync(HttpMethod.Get, path, body: null, token, cancellationToken));

    public async Task<T> PostAsync<T>(string path, object? body, string? token, CancellationToken cancellationToken) =>
        Read<T>(await SendAsync(HttpMethod.Post, path, body, token, cancellationToken));

    public Task PostAsync(string path, string token, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Post, path, body: null, token, cancellationToken);

    public Task PutAsync(string path, object body, string token, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Put, path, body, token, cancellationToken);

    /// <returns>The response body of a 2xx response.</returns>
    /// <exception cref="HttpRequestException">An error status, or no response at all.</exception>
    /// <exception cref="SocketException">The connection was reset while it was being opened.</exception>
    /// <exception cref="TaskCanceledException">The request timed out or the run was cancelled.</exception>
    private async Task<string> SendAsync(
        HttpMethod method,
        string path,
        object? body,
        string? token,
        CancellationToken cancellationToken
    )
    {
        var route = RouteOf(method, path);
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var startedAt = Stopwatch.GetTimestamp();
        HttpStatusCode status;
        string content;
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            status = response.StatusCode;
            content = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            recorder.Record(route, Stopwatch.GetElapsedTime(startedAt), exception.HttpRequestError.ToString());
            throw;
        }
        catch (SocketException exception)
        {
            // HttpClient does not wrap every socket error, e.g. a reset straight after connecting on macOS.
            recorder.Record(route, Stopwatch.GetElapsedTime(startedAt), exception.SocketErrorCode.ToString());
            throw;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            recorder.Record(route, Stopwatch.GetElapsedTime(startedAt), "Timeout");
            throw;
        }

        var code = (int)status;
        recorder.Record(route, Stopwatch.GetElapsedTime(startedAt), code.ToString(CultureInfo.InvariantCulture));
        return code is >= 200 and < 300
            ? content
            : throw new HttpRequestException($"{route} returned {code}: {content}", null, status);
    }

    private static T Read<T>(string content) =>
        JsonSerializer.Deserialize<T>(content, Json)
        ?? throw new JsonException($"Expected a {typeof(T).Name}, got: {content}");

    /// <summary>"student/attempts/12/answers?x=1" becomes "/api/student/attempts/{id}/answers".</summary>
    private static string RouteOf(HttpMethod method, string path)
    {
        var segments = path.Split('?')[0]
            .Split('/')
            .Select(static segment => segment.Length > 0 && segment.All(char.IsAsciiDigit) ? "{id}" : segment);
        return $"{method} /api/{string.Join('/', segments)}";
    }
}
