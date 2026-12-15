import { useCallback, useEffect, useState } from "react";

import { enterFullscreen } from "./useExamMonitor.js";

// Focus can flicker for a moment (a system pop-up, the full-screen animation), so the paper is
// locked only when the student stays away for longer than this.
const GRACE_MS = 700;

/**
 * Locks ("blurs") the exam paper when the student leaves it: another tab or app, the window
 * losing focus, or leaving full screen. The paper stays hidden until the student chooses to
 * return, so the questions cannot be read from behind another window.
 * Returns { reason: "tab" | "focus" | "fullscreen" | null, count, unlock }.
 */
export function usePaperLock(enabled) {
  const [lock, setLock] = useState({ reason: null, count: 0 });

  useEffect(() => {
    if (!enabled) {
      return undefined;
    }
    let timer;
    const lockNow = (reason) => {
      clearTimeout(timer);
      setLock((current) => (current.reason ? current : { reason, count: current.count + 1 }));
    };
    const lockAfterGrace = (reason) => {
      clearTimeout(timer);
      timer = setTimeout(() => lockNow(reason), GRACE_MS);
    };
    const cancel = () => clearTimeout(timer);

    const handleVisibilityChange = () =>
      document.visibilityState === "hidden" ? lockAfterGrace("tab") : cancel();
    const handleBlur = () => lockAfterGrace("focus");
    const handleFullscreenChange = () => {
      if (!document.fullscreenElement) {
        lockNow("fullscreen");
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

  /** Call from a click: it also returns to full screen, which browsers allow only after a click. */
  const unlock = useCallback(() => {
    enterFullscreen();
    setLock((current) => ({ ...current, reason: null }));
  }, []);

  return { reason: enabled ? lock.reason : null, count: lock.count, unlock };
}
