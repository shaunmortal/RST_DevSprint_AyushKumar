using System.Threading.Channels;

using ExamSphere.Api.AiProctoring;
using ExamSphere.Api.Data;
using ExamSphere.Api.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace ExamSphere.Api.Tests;

public class AiSnapshotWorkerTests
{
    private static readonly DateTime ReceivedAt = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0];

    private static readonly SnapshotVerdict Clear = new(
        PhoneVisible: false,
        OtherPerson: false,
        NoPerson: false,
        LookingAway: false,
        NotesOrBook: false,
        Headphones: false,
        OtherScreen: false,
        ImageUnclear: false,
        Confidence: AiConfidence.High,
        Summary: "The student looks at the screen."
    )
    {
        Model = "claude-opus-5-5",
    };

    private static readonly SnapshotVerdict PhoneSeen = Clear with
    {
        PhoneVisible = true,
        Summary = "A phone is on the desk.",
    };

    [Fact]
    public async Task Worker_RecordsOneAiFlag_AtTheTimeTheSnapshotArrived()
    {
        var logs = await RunAsync([new SnapshotJob(7, Jpeg, ReceivedAt)], _ => PhoneSeen);

        var log = Assert.Single(logs);
        Assert.Equal(7, log.AttemptId);
        Assert.Equal(ActivityType.AiFlag, log.EventType);
        Assert.Equal(ReceivedAt, log.RecordedAtUtc);
        Assert.Equal("AI review (claude-opus-5-5, high confidence): phone visible - A phone is on the desk.", log.Details);
    }

    [Fact]
    public async Task Worker_RecordsNothing_ForAClearOrLowConfidenceVerdict()
    {
        var verdicts = new Queue<SnapshotVerdict?>([Clear, PhoneSeen with { Confidence = AiConfidence.Low }, null]);
        var jobs = Enumerable.Range(1, 3).Select(id => new SnapshotJob(id, Jpeg, ReceivedAt)).ToList();

        var logs = await RunAsync(jobs, _ => verdicts.Dequeue());

        Assert.Empty(logs);
    }

    [Fact]
    public async Task Worker_KeepsReviewing_AfterAClassifierFailure()
    {
        var jobs = new List<SnapshotJob> { new(1, Jpeg, ReceivedAt), new(2, Jpeg, ReceivedAt) };

        var logs = await RunAsync(
            jobs,
            job => job.AttemptId == 1 ? throw new HttpRequestException("connection reset") : PhoneSeen
        );

        Assert.Equal(2, Assert.Single(logs).AttemptId);
    }

    // Queues the jobs, lets the worker drain the queue one at a time, and returns the activity it recorded.
    private static async Task<List<ExamActivityLog>> RunAsync(
        IReadOnlyList<SnapshotJob> jobs,
        Func<SnapshotJob, SnapshotVerdict?> classify
    )
    {
        var databaseName = Guid.NewGuid().ToString();
        var services = new ServiceCollection()
            .AddDbContext<AppDbContext>(db => db.UseInMemoryDatabase(databaseName))
            .BuildServiceProvider();
        var queue = Channel.CreateUnbounded<SnapshotJob>();
        foreach (var job in jobs)
        {
            queue.Writer.TryWrite(job);
        }
        queue.Writer.Complete();
        var worker = new AiSnapshotWorker(
            queue,
            new StubClassifier(jobs, classify),
            services.GetRequiredService<IServiceScopeFactory>(),
            new AiProctoringOptions { MaxConcurrentRequests = 1 },
            NullLogger<AiSnapshotWorker>.Instance
        );

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!;

        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ExamActivityLogs.ToListAsync();
    }

    // Answers in queue order: with one call at a time, the worker reviews the jobs in the order they were queued.
    private sealed class StubClassifier(IReadOnlyList<SnapshotJob> jobs, Func<SnapshotJob, SnapshotVerdict?> classify)
        : ISnapshotClassifier
    {
        private int _calls;

        public Task<SnapshotVerdict?> ClassifyAsync(ReadOnlyMemory<byte> jpeg, CancellationToken cancellationToken) =>
            Task.FromResult(classify(jobs[_calls++]));
    }
}
