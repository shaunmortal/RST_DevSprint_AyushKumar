import { useEffect, useRef, useSyncExternalStore } from "react";

import { api } from "../api/client.js";
import {
  readEventBackup,
  readOfflineSince,
  writeEventBackup,
  writeOfflineSince,
} from "./activityBackup.js";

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
  ConnectionLost: "The device lost its internet connection.",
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

// A lost connection is recorded for the examiner but not shown as a warning: the connection
// banner already explains it, and it is rarely the student's fault.
const NO_EVENTS = Object.fromEntries(Object.keys(DETAILS).map((type) => [type, 0]));

export const FULLSCREEN_SUPPORTED = Boolean(document.fullscreenEnabled);
export const FULLSCREEN_UNSUPPORTED =
  "This browser cannot show the exam in full screen, which is required. Use Chrome, Edge or Firefox on a computer.";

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

function subscribeToConnection(onChange) {
  window.addEventListener("online", onChange);
  window.addEventListener("offline", onChange);
  return () => {
    window.removeEventListener("online", onChange);
    window.removeEventListener("offline", onChange);
  };
}

/** The browser's own view of the network. A save that cannot reach the server is the other sign. */
export function useIsOnline() {
  return useSyncExternalStore(subscribeToConnection, () => navigator.onLine);
}

/**
 * Sends events to POST /student/attempts/{id}/activity in order. Events that fail on the network
 * are kept, also in localStorage so a reload or a closed tab does not lose them, and retried by
 * the next report() or by retry(). The first retry() also sends what an earlier visit left.
 */
export function createActivityReporter(attemptId, channel = "browser") {
  let queue = readEventBackup(attemptId, channel);
  let sending = false;
  let stopped = false;

  function setQueue(next) {
    queue = next;
    writeEventBackup(attemptId, channel, queue);
  }

  async function drain() {
    if (sending || stopped) {
      return;
    }
    sending = true;
    while (queue.length > 0) {
      if (stopped) {
        break; // the page moved on: the stored events wait for the next visit
      }
      try {
        await api(`/student/attempts/${attemptId}/activity`, { method: "POST", body: queue[0] });
        setQueue(queue.slice(1));
      } catch (error) {
        if (error.status === 0 || error.status >= 500) {
          break; // offline or server trouble: keep the event, retry on 'online' or the next event
        }
        // 409 means the attempt is finished, so nothing more can be recorded; other errors cannot succeed on retry.
        setQueue(error.status === 409 ? [] : queue.slice(1));
      }
    }
    sending = false;
  }

  return {
    report(event) {
      if (!stopped) {
        setQueue([...queue, event]);
        drain();
      }
    },
    retry: () => drain(),
    // Unsent events stay stored: the next visit sends them, or drops them on the server's 409.
    stop() {
      stopped = true;
    },
  };
}

/**
 * Records tab switches, focus loss, full-screen exits, copy/cut/paste/right-click attempts and
 * lost connections while `enabled`. Leaving the tab or window, or losing the connection, counts
 * only after more than 2 seconds.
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
    // A reload or a closed tab while offline keeps the moment the connection was lost.
    let offlineAt = readOfflineSince(attemptId) ?? (navigator.onLine ? null : Date.now());
    if (offlineAt !== null) {
      writeOfflineSince(attemptId, offlineAt);
    }

    const record = (eventType, durationSeconds) => {
      const count = countsRef.current[eventType] + 1;
      countsRef.current = { ...countsRef.current, [eventType]: count };
      const warningShown = WARNINGS[eventType]?.(count) ?? null;
      if (warningShown) {
        onWarningRef.current({ eventType, message: warningShown, counts: countsRef.current });
      }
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
    const handleOffline = () => {
      offlineAt ??= Date.now();
      writeOfflineSince(attemptId, offlineAt);
    };
    const handleOnline = () => {
      if (offlineAt !== null) {
        recordIfAway("ConnectionLost", offlineAt);
        offlineAt = null;
        writeOfflineSince(attemptId, null);
      }
      reporter.retry(); // events kept while offline
    };

    const listeners = [
      [document, "visibilitychange", handleVisibilityChange],
      [window, "blur", handleBlur],
      [window, "focus", handleFocus],
      [document, "fullscreenchange", handleFullscreenChange],
      [window, "offline", handleOffline],
      [window, "online", handleOnline],
      ...Object.keys(BLOCKED_EVENTS).map((type) => [document, type, handleBlocked]),
    ];
    for (const [target, type, listener] of listeners) {
      target.addEventListener(type, listener);
    }
    // After the mount settles (a development double mount stops the first one before this runs):
    // record a connection lost before a reload, and send events an earlier visit left unsent.
    const resume = setTimeout(() => {
      if (offlineAt !== null && navigator.onLine) {
        handleOnline();
      } else {
        reporter.retry();
      }
    }, 0);
    return () => {
      clearTimeout(resume);
      for (const [target, type, listener] of listeners) {
        target.removeEventListener(type, listener);
      }
      reporter.stop();
    };
  }, [attemptId, enabled]);
}
