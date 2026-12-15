using System.Collections.Concurrent;
using System.Threading.Channels;

using ExamSphere.Api.AiProctoring;
using ExamSphere.Api.Data;
using ExamSphere.Api.Hubs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;

using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace ExamSphere.Api.Tests;

public class AiSnapshotWorkerTests
{
    private const int ExamId = 70;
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

    private readonly RecordingHub _hub = new();

    [Fact]
    public async Task Worker_RecordsOneAiFlag_AtTheTimeTheSnapshotArrived()
    {
        var logs = await RunAsync([new SnapshotJob(7, ExamId, Jpeg, ReceivedAt)], _ => PhoneSeen);

        var log = Assert.Single(logs);
        Assert.Equal(7, log.AttemptId);
        Assert.Equal(ActivityType.AiFlag, log.EventType);
        Assert.Equal(ReceivedAt, log.RecordedAtUtc);
        Assert.Equal("AI review (claude-opus-5-5, high confidence): phone visible - A phone is on the desk.", log.Details);
    }

    [Fact]
    public async Task Worker_TellsTheLiveMonitorOfTheExam_AfterRecordingAFlag()
    {
        await RunAsync([new SnapshotJob(7, ExamId, Jpeg, ReceivedAt)], _ => PhoneSeen);

        Assert.Equal($"{MonitorHub.MonitorChanged} to {MonitorHub.ExamGroup(ExamId)}", Assert.Single(_hub.Pushes));
    }

    [Fact]
    public async Task Worker_RecordsNothing_ForAClearOrLowConfidenceVerdict()
    {
        var verdicts = new Queue<SnapshotVerdict?>([Clear, PhoneSeen with { Confidence = AiConfidence.Low }, null]);
        var jobs = Enumerable.Range(1, 3).Select(id => new SnapshotJob(id, ExamId, Jpeg, ReceivedAt)).ToList();

        var logs = await RunAsync(jobs, _ => verdicts.Dequeue());

        Assert.Empty(logs);
        Assert.Empty(_hub.Pushes);
    }

    [Fact]
    public async Task Worker_KeepsReviewing_AfterAClassifierFailure()
    {
        var jobs = new List<SnapshotJob> { new(1, ExamId, Jpeg, ReceivedAt), new(2, ExamId, Jpeg, ReceivedAt) };

        var logs = await RunAsync(
            jobs,
            job => job.AttemptId == 1 ? throw new HttpRequestException("connection reset") : PhoneSeen
        );

        Assert.Equal(2, Assert.Single(logs).AttemptId);
    }

    // Queues the jobs, lets the worker drain the queue one at a time, and returns the activity it recorded.
    private async Task<List<ExamActivityLog>> RunAsync(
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
            new MonitorNotifier(_hub, TimeProvider.System, NullLogger<MonitorNotifier>.Instance),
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

    // Records each live monitor push as "method to group"; the worker only ever sends to a group.
    private sealed class RecordingHub : IHubContext<MonitorHub>, IHubClients
    {
        public ConcurrentQueue<string> Pushes { get; } = new();

        IHubClients IHubContext<MonitorHub>.Clients => this;

        public IGroupManager Groups => throw new NotSupportedException();

        public IClientProxy Group(string groupName) => new GroupProxy(groupName, Pushes);

        public IClientProxy All => throw new NotSupportedException();

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();

        public IClientProxy Client(string connectionId) => throw new NotSupportedException();

        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) =>
            throw new NotSupportedException();

        IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) =>
            throw new NotSupportedException();

        public IClientProxy User(string userId) => throw new NotSupportedException();

        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
    }

    private sealed class GroupProxy(string group, ConcurrentQueue<string> pushes) : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            pushes.Enqueue($"{method} to {group}");
            return Task.CompletedTask;
        }
    }
}
