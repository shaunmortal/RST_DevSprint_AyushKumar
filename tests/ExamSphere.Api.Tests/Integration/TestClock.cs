namespace ExamSphere.Api.Tests.Integration;

/// <summary>
/// The server clock during integration tests: it stays at the time a test sets. Only GetUtcNow is
/// overridden, so timers such as the auto-submit service's PeriodicTimer keep running in real time.
/// </summary>
public sealed class TestClock : TimeProvider
{
    // Read by the auto-submit service on another thread, hence the atomic access.
    private long _utcTicks = TimeProvider.System.GetUtcNow().UtcTicks;

    public void Set(DateTimeOffset now) => Interlocked.Exchange(ref _utcTicks, now.UtcTicks);

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);
}
