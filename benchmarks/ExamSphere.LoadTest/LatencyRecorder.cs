using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace ExamSphere.LoadTest;

/// <summary>
/// Collects one sample per API call from many concurrent students and summarizes them per route as Markdown tables:
/// request count, errors, requests per second over the scenario's wall time, and latency percentiles.
/// </summary>
internal sealed class LatencyRecorder
{
    private readonly ConcurrentQueue<Sample> _samples = new();

    /// <param name="outcome">The HTTP status code, or the kind of failure when there was no response.</param>
    public void Record(string route, TimeSpan elapsed, string outcome) =>
        _samples.Enqueue(new(route, elapsed, outcome));

    /// <summary>One row per route, in the order a student first calls them, plus a total row.</summary>
    public string LatencyTable(TimeSpan wallTime)
    {
        var table = new StringBuilder()
            .AppendLine("| Endpoint | Requests | Errors | Req/s | p50 ms | p95 ms | p99 ms | Max ms |")
            .AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        var samples = _samples.ToArray();
        if (samples.Length == 0)
        {
            return table.AppendLine("| (no requests) | 0 | 0 | 0 | | | | |").ToString();
        }
        foreach (var route in samples.GroupBy(static sample => sample.Route))
        {
            AppendRow(table, $"`{route.Key}`", [.. route], wallTime);
        }
        AppendRow(table, "**All requests**", samples, wallTime);
        return table.ToString();
    }

    /// <summary>How many responses each status code (or failure kind) got, most frequent first.</summary>
    public string OutcomeTable()
    {
        var table = new StringBuilder().AppendLine("| Status | Responses |").AppendLine("| --- | ---: |");
        var counts = _samples.CountBy(static sample => sample.Outcome).OrderByDescending(static pair => pair.Value);
        foreach (var (outcome, count) in counts)
        {
            table.AppendLine(CultureInfo.InvariantCulture, $"| {outcome} | {count} |");
        }
        return table.ToString();
    }

    private static void AppendRow(StringBuilder table, string name, Sample[] samples, TimeSpan wallTime)
    {
        double[] milliseconds = [.. samples.Select(static sample => sample.Elapsed.TotalMilliseconds).Order()];
        var errors = samples.Count(static sample => !sample.IsSuccess);
        table.AppendLine(
            CultureInfo.InvariantCulture,
            $"| {name} | {samples.Length} | {errors} | {samples.Length / wallTime.TotalSeconds:0.0} | "
                + $"{Percentile(milliseconds, 50):0.0} | {Percentile(milliseconds, 95):0.0} | "
                + $"{Percentile(milliseconds, 99):0.0} | {milliseconds[^1]:0.0} |"
        );
    }

    /// <summary>Nearest-rank percentile of an ascending, non-empty array.</summary>
    private static double Percentile(double[] sorted, int percent) =>
        sorted[Math.Max(0, (int)Math.Ceiling(percent / 100.0 * sorted.Length) - 1)];

    private sealed record Sample(string Route, TimeSpan Elapsed, string Outcome)
    {
        public bool IsSuccess => Outcome.StartsWith('2');
    }
}
