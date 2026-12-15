namespace ExamSphere.Api.Services;

/// <summary>
/// Spaces out the live monitor's signals for one attempt. Answer saves, activity events and camera clips can come
/// every second, but the examiner's page only needs to know that something changed: at most one signal per
/// <see cref="Window"/>, and a change inside the window is still signaled once, at its end. So the monitor is never
/// more than one window behind. Times are monotonic, so a change of the system clock cannot stall the signals.
/// </summary>
public sealed class SignalThrottle(TimeProvider clock)
{
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(3);

    private readonly long origin = clock.GetTimestamp();
    private readonly Lock gate = new();

    // When each attempt's last signal was sent or is scheduled. An entry over one window old decides nothing
    // (see Next), so such entries are pruned and the map only holds attempts that changed in the last seconds.
    private readonly Dictionary<int, TimeSpan> slots = [];
    private TimeSpan nextPruneAt = TimeSpan.Zero;

    /// <summary>
    /// When to signal a change of this attempt that happened just now: after the returned delay (zero: at once), or
    /// not at all (null) because a signal already scheduled for later covers it.
    /// </summary>
    public TimeSpan? Reserve(int attemptId)
    {
        var now = clock.GetElapsedTime(origin);
        lock (gate)
        {
            PruneExpired(now);
            var (delay, slot) = Next(slots.TryGetValue(attemptId, out var last) ? last : null, now);
            slots[attemptId] = slot;
            return delay;
        }
    }

    /// <summary>
    /// The throttling decision for a change at <paramref name="now"/>, given the attempt's last signal slot (null if
    /// none): the delay before signaling (null when the scheduled signal covers the change) and the new slot.
    /// </summary>
    public static (TimeSpan? Delay, TimeSpan Slot) Next(TimeSpan? lastSlot, TimeSpan now)
    {
        if (lastSlot is not TimeSpan last || now >= last + Window)
        {
            return (TimeSpan.Zero, now);
        }
        if (last > now)
        {
            return (null, last);
        }
        var slot = last + Window;
        return (slot - now, slot);
    }

    private void PruneExpired(TimeSpan now)
    {
        if (now < nextPruneAt)
        {
            return;
        }
        foreach (var (attemptId, slot) in slots)
        {
            if (now >= slot + Window)
            {
                slots.Remove(attemptId);
            }
        }
        nextPruneAt = now + Window;
    }
}
