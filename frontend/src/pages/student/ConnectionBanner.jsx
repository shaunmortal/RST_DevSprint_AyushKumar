import { useEffect, useState } from "react";

import { useIsOnline } from "../../hooks/useExamMonitor.js";
import { countLabel, formatCountdown, formatTime } from "../../utils/format.js";

const BACK_ONLINE_MESSAGE_MS = 6000;

/**
 * Tells the student what happens while the connection is down. The timer does not pause (nobody
 * gets extra time) and only answers that reach the server before the deadline count, so the banner
 * says so plainly, counts the answers waiting on this device and asks the browser to warn before
 * the tab is closed or refreshed (an offline refresh could not even load the page again).
 */
export function ConnectionBanner({ saveStatus, pendingCount, deadlineUtc, remainingMs }) {
  const online = useIsOnline();
  const offline = !online || saveStatus === "offline";
  // offlineAt is the countdown value when the connection was lost, so the time offline is
  // measured on the same ticking clock as the timer.
  const [connection, setConnection] = useState({ offlineAt: null, backOnline: false });

  // Adjusting state while rendering (not in an effect) when the connection changes.
  if (offline && connection.offlineAt === null) {
    setConnection({ offlineAt: remainingMs, backOnline: false });
  } else if (!offline && connection.offlineAt !== null) {
    setConnection({ offlineAt: null, backOnline: true });
  }

  useEffect(() => {
    if (!connection.backOnline) {
      return undefined;
    }
    const timer = setTimeout(
      () => setConnection((current) => ({ ...current, backOnline: false })),
      BACK_ONLINE_MESSAGE_MS,
    );
    return () => clearTimeout(timer);
  }, [connection.backOnline]);

  const unsaved = offline || pendingCount > 0;
  useEffect(() => {
    if (!unsaved) {
      return undefined;
    }
    const warnBeforeLeaving = (event) => event.preventDefault();
    window.addEventListener("beforeunload", warnBeforeLeaving);
    return () => window.removeEventListener("beforeunload", warnBeforeLeaving);
  }, [unsaved]);

  if (offline) {
    const offlineSeconds = ((connection.offlineAt ?? remainingMs) - remainingMs) / 1000;
    // Only the first part is a live region, so a screen reader announces it once: the time
    // offline below changes every second and the count with every answer.
    return (
      <div className="exam-alerts">
        <div className="alert alert-error">
          <div role="alert">
            <strong>No connection.</strong> The timer keeps running, and only answers that reach the
            server before {formatTime(deadlineUtc)} count. Do not close or refresh this tab.
          </div>
          <div className="small">
            Offline for {formatCountdown(offlineSeconds)}.{" "}
            {pendingCount > 0
              ? `${countLabel(pendingCount, "answer")} kept on this device will be sent automatically when the connection returns.`
              : "Every answer you chose before is already saved on the server."}
          </div>
        </div>
      </div>
    );
  }
  if (connection.backOnline) {
    return (
      <div className="exam-alerts">
        <div className="alert alert-success">
          <output>
            Connection restored.{" "}
            {pendingCount > 0
              ? "Sending the answers kept on this device..."
              : "All your answers are saved."}
          </output>
        </div>
      </div>
    );
  }
  return null;
}
