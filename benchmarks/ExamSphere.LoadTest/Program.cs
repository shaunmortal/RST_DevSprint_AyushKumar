using System.Text.Json;

using ExamSphere.LoadTest;

LoadTestSettings settings;
try
{
    settings = LoadTestSettings.Parse(args);
}
catch (ArgumentException exception)
{
    await Console.Error.WriteLineAsync($"{exception.Message}{Environment.NewLine}{LoadTestSettings.Usage}");
    return 2;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

using var http = new HttpClient { BaseAddress = settings.ApiUrl };
try
{
    return await LoadTestRun.RunAsync(settings, http, Console.Out, cancellation.Token) ? 0 : 1;
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    await Console.Error.WriteLineAsync("Cancelled.");
    return 130;
}
catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
{
    // Setup or the results poll failed: there is nothing meaningful to report.
    await Console.Error.WriteLineAsync($"The load test stopped: {exception.Message}");
    return 1;
}
