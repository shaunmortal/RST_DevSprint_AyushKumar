import { useCallback, useEffect, useState } from "react";

import { enterFullscreen, useIsFullscreen } from "./useExamMonitor.js";

// Focus can flicker for a moment (a system pop-up, the full-screen animation), so the paper is
// locked only when the student stays away for longer than this.
const GRACE_MS = 700;

/**
 * Locks ("blurs") the exam paper while the student is not taking it properly:
 * - away: another tab or app, or the window lost focus. Stays locked until the student returns.
 * - fullscreen: full screen is compulsory, so the paper is locked whenever it is off, including
 *   right after a page refresh and in browsers that cannot show full screen at all.
 * Returns { awayReason: "tab" | "focus" | null, fullscreenMissing, count, unlock }. `count` is how
 * many times the student left the paper (switching away or leaving full screen).
 */
export function usePaperLock(enabled) {
  const [away, setAway] = useState({ reason: null, count: 0 });
  const isFullscreen = useIsFullscreen();

  useEffect(() => {
    if (!enabled) {
      return undefined;
    }
    let timer;
    const lockNow = (reason) => {
      clearTimeout(timer);
      setAway((current) => (current.reason ? current : { reason, count: current.count + 1 }));
    };
    const lockAfterGrace = (reason) => {
      clearTimeout(timer);
      timer = setTimeout(() => lockNow(reason), GRACE_MS);
    };
    const cancel = () => clearTimeout(timer);

    const handleVisibilityChange = () =>
      document.visibilityState === "hidden" ? lockAfterGrace("tab") : cancel();
    const handleBlur = () => lockAfterGrace("focus");
    // Leaving full screen needs no lock of its own: the paper stays locked while it is off.
    const handleFullscreenChange = () => {
      if (!document.fullscreenElement) {
        setAway((current) => ({ ...current, count: current.count + 1 }));
      }
    };

    const listeners = [
      [document, "visibilitychange", handleVisibilityChange],
      [window, "blur", handleBlur],
      [window, "focus", cancel],
      [document, "fullscreenchange", handleFullscreenChange],
    ];
    for (const [target, type, listener] of listeners) {
      target.addEventListener(type, listener);
    }
    return () => {
      cancel();
      for (const [target, type, listener] of listeners) {
        target.removeEventListener(type, listener);
      }
    };
  }, [enabled]);

  /** Call from a click: browsers allow entering full screen only right after a user action. */
  const unlock = useCallback(() => {
    enterFullscreen();
    setAway((current) => ({ ...current, reason: null }));
  }, []);

  return {
    awayReason: enabled ? away.reason : null,
    fullscreenMissing: enabled && !isFullscreen,
    count: away.count,
    unlock,
  };
}
