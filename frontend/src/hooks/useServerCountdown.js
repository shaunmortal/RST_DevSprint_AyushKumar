import { useCallback, useEffect, useRef, useState } from "react";

const TICK_MS = 1000;

/** Server time now, from the last server timestamp plus the time elapsed since it arrived. */
function estimateServerNow(sync) {
  // The larger of the two clocks: setting the device clock back cannot add time (the monotonic
  // clock wins), and a laptop sleep, which pauses the monotonic clock on some systems, still
  // counts (the device clock wins). Setting the clock forward makes the countdown reach zero
  // early, so the exam page asks the server before it treats the time as over.
  const elapsed = Math.max(performance.now() - sync.monotonicMs, Date.now() - sync.deviceMs);
  return sync.serverMs + elapsed;
}

function clockSync(serverNowUtc) {
  return {
    serverMs: Date.parse(serverNowUtc),
    monotonicMs: performance.now(),
    deviceMs: Date.now(),
  };
}

/**
 * Countdown to `deadlineUtc` measured on the server's clock, so a wrong device clock cannot add
 * time. It is display only: the server finalizes the attempt at the deadline on its own.
 *
 * Returns { remainingMs, syncClock(serverNowUtc), serverNow() }; serverNow() is the estimated
 * server time in milliseconds. `onExpire` runs once when the time reaches zero; a later
 * syncClock with time left re-arms it.
 */
export function useServerCountdown(deadlineUtc, serverNowUtc, onExpire) {
  const [remainingMs, setRemainingMs] = useState(() =>
    Math.max(0, Date.parse(deadlineUtc) - Date.parse(serverNowUtc)),
  );
  const syncRef = useRef(null);
  const expiredRef = useRef(false);
  const onExpireRef = useRef(onExpire);

  useEffect(() => {
    onExpireRef.current = onExpire;
  }, [onExpire]);

  useEffect(() => {
    syncRef.current = clockSync(serverNowUtc);
    expiredRef.current = false;
    const deadline = Date.parse(deadlineUtc);
    const timer = setInterval(() => {
      const remaining = Math.max(0, deadline - estimateServerNow(syncRef.current));
      setRemainingMs(remaining);
      if (remaining === 0 && !expiredRef.current) {
        expiredRef.current = true;
        onExpireRef.current();
      }
    }, TICK_MS);
    return () => clearInterval(timer);
  }, [deadlineUtc, serverNowUtc]);

  /** Starts again from a fresh server timestamp (e.g. from each save response). */
  const syncClock = useCallback((serverNow) => {
    syncRef.current = clockSync(serverNow);
    expiredRef.current = false;
  }, []);

  const serverNow = useCallback(() => estimateServerNow(syncRef.current), []);

  return { remainingMs, syncClock, serverNow };
}
