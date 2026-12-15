import { useEffect, useRef, useSyncExternalStore } from "react";

import { api } from "../api/client.js";

// Best-effort browser activity monitoring during an exam. The events are review signals for the
// examiner only: they never change marks, and they can neither prove nor prevent cheating.

const AWAY_THRESHOLD_MS = 2000;

const BLOCKED_EVENTS = { copy: "Copy", cut: "Cut", paste: "Paste", contextmenu: "ContextMenu" };

const DETAILS = {
  TabHidden: "The exam tab was hidden (another tab, another app or a minimised window).",
  WindowBlur: "The exam window lost focus while it was still visible.",
  FullscreenExit: "Left full-screen mode.",
  Copy: "Tried to copy text.",
  Cut: "Tried to cut text.",
  Paste: "Tried to paste text.",
  ContextMenu: "Tried to open the right-click menu.",
};

const WARNINGS = {
  TabHidden: (n) => `Tab switch recorded (${n}). Leaving the exam is logged for the examiner.`,
  WindowBlur: (n) => `Focus loss recorded (${n}). Keep the exam window active.`,
  FullscreenExit: (n) => `Full-screen exit recorded (${n}). Please return to full screen.`,
  Copy: (n) => `Copying is not allowed during the exam. Attempt recorded (${n}).`,
  Cut: (n) => `Cutting text is not allowed during the exam. Attempt recorded (${n}).`,
  Paste: (n) => `Pasting is not allowed during the exam. Attempt recorded (${n}).`,
  ContextMenu: (n) => `Right-click is not allowed during the exam. Attempt recorded (${n}).`,
};

const NO_EVENTS = Object.fromEntries(Object.keys(WARNINGS).map((type) => [type, 0]));

export const FULLSCREEN_SUPPORTED = Boolean(document.fullscreenEnabled);

/** Call from a click handler: browsers only allow full screen right after a user action. */
export function enterFullscreen() {
  if (FULLSCREEN_SUPPORTED && !document.fullscreenElement) {
    // A refusal is not an error here: the exam screen keeps offering the "Enter full screen" button.
    document.documentElement.requestFullscreen().catch(() => {});
  }
}

function subscribeToFullscreen(onChange) {
  document.addEventListener("fullscreenchange", onChange);
  return () => document.removeEventListener("fullscreenchange", onChange);
}

export function useIsFullscreen() {
  return useSyncExternalStore(subscribeToFullscreen, () => Boolean(document.fullscreenElement));
}

/** Sends events in order. Events that fail on the network are kept and retried later. */
function createActivityReporter(attemptId) {
  let queue = [];
  let sending = false;
  let stopped = false;

  async function drain() {
    if (sending || stopped) {
      return;
    }
    sending = true;
    while (queue.length > 0) {
      try {
        await api(`/student/attempts/${attemptId}/activity`, { method: "POST", body: queue[0] });
        queue = queue.slice(1);
      } catch (error) {
        if (error.status === 0 || error.status >= 500) {
          break; // offline or server trouble: keep the event, retry on 'online' or the next event
        }
        // 409 means the attempt is finished, so nothing more can be recorded; other errors cannot succeed on retry.
        queue = error.status === 409 ? [] : queue.slice(1);
      }
    }
    sending = false;
  }

  return {
    report(event) {
      if (!stopped) {
        queue = [...queue, event];
        drain();
      }
    },
    retry: () => drain(),
    stop() {
      stopped = true;
      queue = []; // the exam is over; unsent events would be refused (409) anyway
    },
  };
}

/**
 * Records tab switches, focus loss, full-screen exits and copy/cut/paste/right-click attempts
 * while `enabled`. Leaving the tab or window counts only after more than 2 seconds away.
 * onWarning({ eventType, message, counts }) receives the exact text shown to the student,
 * which is also stored with the event.
 */
export function useExamMonitor({ attemptId, enabled, onWarning }) {
  const onWarningRef = useRef(onWarning);
  const countsRef = useRef(NO_EVENTS);

  useEffect(() => {
    onWarningRef.current = onWarning;
  }, [onWarning]);

  useEffect(() => {
    if (!enabled) {
      return undefined;
    }
    const reporter = createActivityReporter(attemptId);
    let hiddenAt = null;
    let blurredAt = null;

    const record = (eventType, durationSeconds) => {
      const count = countsRef.current[eventType] + 1;
      countsRef.current = { ...countsRef.current, [eventType]: count };
      const warningShown = WARNINGS[eventType](count);
      onWarningRef.current({ eventType, message: warningShown, counts: countsRef.current });
      reporter.report({
        eventType,
        details: DETAILS[eventType],
        warningShown,
        durationSeconds,
        clientTime: new Date().toISOString(),
      });
    };
    const recordIfAway = (eventType, since) => {
      const awayMs = Date.now() - since;
      if (awayMs > AWAY_THRESHOLD_MS) {
        record(eventType, Math.round(awayMs / 1000));
      }
    };

    const handleVisibilityChange = () => {
      if (document.visibilityState === "hidden") {
        hiddenAt = Date.now();
        blurredAt = null; // reported as a tab switch, not also as a focus loss
      } else if (hiddenAt !== null) {
        recordIfAway("TabHidden", hiddenAt);
        hiddenAt = null;
      }
    };
    const handleBlur = () => {
      if (document.visibilityState === "visible") {
        blurredAt = Date.now();
      }
    };
    const handleFocus = () => {
      if (blurredAt !== null) {
        recordIfAway("WindowBlur", blurredAt);
        blurredAt = null;
      }
    };
    const handleFullscreenChange = () => {
      if (!document.fullscreenElement) {
        record("FullscreenExit");
      }
    };
    const handleBlocked = (event) => {
      event.preventDefault();
      record(BLOCKED_EVENTS[event.type]);
    };

    const listeners = [
      [document, "visibilitychange", handleVisibilityChange],
      [window, "blur", handleBlur],
      [window, "focus", handleFocus],
      [document, "fullscreenchange", handleFullscreenChange],
      [window, "online", reporter.retry],
      ...Object.keys(BLOCKED_EVENTS).map((type) => [document, type, handleBlocked]),
    ];
    for (const [target, type, listener] of listeners) {
      target.addEventListener(type, listener);
    }
    return () => {
      for (const [target, type, listener] of listeners) {
        target.removeEventListener(type, listener);
      }
      reporter.stop();
    };
  }, [attemptId, enabled]);
}
