namespace ExamSphere.LoadTest;

/// <summary>
/// One HTTP client per student, as every student has their own browser, each with its connection opened before the
/// clock starts. Hundreds of connects in the same millisecond from one machine overflow the API's listen queue (macOS
/// caps it at 128) and the kernel resets some of them: an artifact of the load generator, not of the API.
/// </summary>
internal sealed class StudentConnections : IDisposable
{
    private const int ParallelConnects = 16;
    private static readonly Uri LivenessPath = new("/health/live", UriKind.Relative);

    private readonly HttpClient[] _clients;

    private StudentConnections(HttpClient[] clients) => _clients = clients;

    public IReadOnlyList<HttpClient> Clients => _clients;

    public static async Task<StudentConnections> OpenAsync(Uri apiUrl, int count, CancellationToken cancellationToken)
    {
        var clients = Enumerable.Range(0, count).Select(_ => new HttpClient { BaseAddress = apiUrl });
        var connections = new StudentConnections([.. clients]);
        try
        {
            // A liveness probe opens the connection; it is not logged or rate limited by the API.
            await Parallel.ForEachAsync(
                connections._clients,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = ParallelConnects,
                    CancellationToken = cancellationToken,
                },
                static async (client, token) =>
                {
                    using var response = await client.GetAsync(LivenessPath, token);
                    response.EnsureSuccessStatusCode();
                }
            );
            return connections;
        }
        catch
        {
            connections.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }
    }
}
