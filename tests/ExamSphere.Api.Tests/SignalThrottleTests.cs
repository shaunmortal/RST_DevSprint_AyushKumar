using ExamSphere.Api.Services;

namespace ExamSphere.Api.Tests;

public class SignalThrottleTests
{
    private static readonly TimeSpan Window = SignalThrottle.Window;
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    [Fact]
    public void Next_SignalsAtOnce_TheFirstChange()
    {
        var now = TimeSpan.FromSeconds(10);

        var (delay, slot) = SignalThrottle.Next(lastSlot: null, now);

        Assert.Equal(TimeSpan.Zero, delay);
        Assert.Equal(now, slot);
    }

    [Fact]
    public void Next_DelaysAChangeInsideTheWindow_UntilTheWindowEnds()
    {
        var sentAt = TimeSpan.FromSeconds(10);

        var (delay, slot) = SignalThrottle.Next(sentAt, sentAt + Second);

        Assert.Equal(Window - Second, delay);
        Assert.Equal(sentAt + Window, slot);
    }

    [Fact]
    public void Next_SendsNothingMore_WhileADelayedSignalIsPending()
    {
        var scheduledAt = TimeSpan.FromSeconds(13);

        var (delay, slot) = SignalThrottle.Next(scheduledAt, scheduledAt - Second);

        Assert.Null(delay); // the scheduled signal comes after this change, so it covers it
        Assert.Equal(scheduledAt, slot);
    }

    [Theory]
    [InlineData(0)] // exactly one window after the last signal
    [InlineData(5)]
    public void Next_SignalsAtOnce_OnceTheWindowHasPassed(int secondsAfterWindow)
    {
        var sentAt = TimeSpan.FromSeconds(10);
        var now = sentAt + Window + TimeSpan.FromSeconds(secondsAfterWindow);

        var (delay, slot) = SignalThrottle.Next(sentAt, now);

        Assert.Equal(TimeSpan.Zero, delay);
        Assert.Equal(now, slot);
    }

    [Fact]
    public void Reserve_SendsOneSignalPerWindow_AndOneMoreAtTheEndForLaterChanges()
    {
        var clock = new ManualClock();
        var throttle = new SignalThrottle(clock);

        var first = throttle.Reserve(attemptId: 1);
        clock.Advance(Second);
        var second = throttle.Reserve(attemptId: 1);
        clock.Advance(Second);
        var third = throttle.Reserve(attemptId: 1);

        Assert.Equal(TimeSpan.Zero, first);
        Assert.Equal(Window - Second, second); // sent when the window ends
        Assert.Null(third); // already covered by the second one
    }

    [Fact]
    public void Reserve_KeepsAttemptsApart()
    {
        var clock = new ManualClock();
        var throttle = new SignalThrottle(clock);

        throttle.Reserve(attemptId: 1);

        Assert.Equal(TimeSpan.Zero, throttle.Reserve(attemptId: 2));
    }

    [Fact]
    public void Reserve_SignalsAtOnce_AfterAQuietPeriod()
    {
        var clock = new ManualClock();
        var throttle = new SignalThrottle(clock);
        throttle.Reserve(attemptId: 1);
        throttle.Reserve(attemptId: 2);

        clock.Advance(TimeSpan.FromMinutes(10)); // old entries are pruned on the way
        var delay = throttle.Reserve(attemptId: 1);

        Assert.Equal(TimeSpan.Zero, delay);
    }

    /// <summary>A monotonic clock the test moves by hand.</summary>
    private sealed class ManualClock : TimeProvider
    {
        private long ticks = TimeSpan.FromHours(1).Ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public void Advance(TimeSpan time) => ticks += time.Ticks;
    }
}
