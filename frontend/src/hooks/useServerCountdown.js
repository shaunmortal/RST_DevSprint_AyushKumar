import { useCallback, useEffect, useRef, useState } from "react";

const TICK_MS = 1000;

/**
 * Countdown to `deadlineUtc` measured on the server's clock, so a wrong device clock cannot add time.
 * offset = server time - device time; remaining = deadline - (device now + offset).
 * Display only: the server finalizes the attempt at the deadline on its own.
 *
 * Returns { remainingMs, syncClock(serverNowUtc) }. `onExpire` runs once when the time reaches zero.
 */
export function useServerCountdown(deadlineUtc, serverNowUtc, onExpire) {
  const [remainingMs, setRemainingMs] = useState(() =>
    Math.max(0, Date.parse(deadlineUtc) - Date.parse(serverNowUtc)),
  );
  const offsetRef = useRef(0);
  const onExpireRef = useRef(onExpire);

  useEffect(() => {
    onExpireRef.current = onExpire;
  }, [onExpire]);

  useEffect(() => {
    offsetRef.current = Date.parse(serverNowUtc) - Date.now();
    const deadline = Date.parse(deadlineUtc);
    let expired = false;
    const timer = setInterval(() => {
      const remaining = Math.max(0, deadline - (Date.now() + offsetRef.current));
      setRemainingMs(remaining);
      if (remaining === 0 && !expired) {
        expired = true;
        onExpireRef.current();
      }
    }, TICK_MS);
    return () => clearInterval(timer);
  }, [deadlineUtc, serverNowUtc]);

  /** Re-measures the offset from a fresh server timestamp (e.g. from each save response). */
  const syncClock = useCallback((serverNow) => {
    offsetRef.current = Date.parse(serverNow) - Date.now();
  }, []);

  return { remainingMs, syncClock };
}
