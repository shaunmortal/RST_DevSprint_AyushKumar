import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import { useEffect, useRef, useState } from "react";

import { API_URL, getToken } from "../api/client.js";

// Channels of the live monitor hub (SignalR). The hub only says that something changed, or carries the
// examiner's message: every piece of monitor data still comes from the REST API.

const HUB_URL = `${API_URL}/hubs/monitor`;
// Reconnect quickly after a short drop, then keep trying every 30 seconds while the page is open.
const RETRY_DELAYS_MS = [0, 2000, 5000, 10_000, 30_000];

function retryDelay(retryCount) {
  return RETRY_DELAYS_MS[Math.min(retryCount, RETRY_DELAYS_MS.length - 1)];
}

function createConnection() {
  return (
    new HubConnectionBuilder()
      // A WebSocket cannot carry an Authorization header, so the client sends the token in the URL; the API
      // accepts that on this hub only. No cookies are involved.
      .withUrl(HUB_URL, { accessTokenFactory: () => getToken() ?? "", withCredentials: false })
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: ({ previousRetryCount }) => retryDelay(previousRetryCount),
      })
      // The page shows the connection state; a dropped connection is not a console error.
      .configureLogging(LogLevel.None)
      .build()
  );
}

/**
 * Keeps one hub channel open while mounted: connects, calls the hub method `join` with `id`, and joins
 * again after every reconnect. Reconnects on its own, also when the first try fails. `handlers` maps
 * hub events to callbacks; `onJoined` runs after every successful join.
 * Returns "connecting" | "live" | "reconnecting" | "unavailable" (the server refused the channel).
 */
function useHubChannel(join, id, handlers, onJoined) {
  const callbacksRef = useRef({ handlers, onJoined });
  const [state, setState] = useState({ key: null, status: "connecting" });
  const key = `${join}:${id}`;

  useEffect(() => {
    callbacksRef.current = { handlers, onJoined };
  });

  useEffect(() => {
    const connection = createConnection();
    let stopped = false;
    let retryTimer = null;
    let failedStarts = 0;
    const report = (status) => {
      if (!stopped) {
        setState({ key, status });
      }
    };

    for (const name of Object.keys(callbacksRef.current.handlers)) {
      connection.on(name, (...args) => callbacksRef.current.handlers[name]?.(...args));
    }

    async function joinChannel() {
      try {
        await connection.invoke(join, id);
        report("live");
        callbacksRef.current.onJoined?.();
      } catch {
        // Still connected means the server refused the channel: asking again cannot help. Otherwise the
        // connection dropped during the call and the reconnect joins again.
        if (connection.state === HubConnectionState.Connected) {
          report("unavailable");
          stopped = true;
          connection.stop();
        }
      }
    }

    async function start() {
      try {
        await connection.start();
      } catch {
        if (!stopped) {
          report("reconnecting");
          failedStarts += 1;
          retryTimer = setTimeout(start, retryDelay(failedStarts));
        }
        return;
      }
      failedStarts = 0;
      await joinChannel();
    }

    connection.onreconnecting(() => report("reconnecting"));
    connection.onreconnected(joinChannel);
    // Closed by the server, for example when the login expired: start again. If the user is logged out,
    // the page's next API call takes them to the login screen, which ends this channel.
    connection.onclose(() => {
      if (!stopped) {
        report("reconnecting");
        retryTimer = setTimeout(start, retryDelay(1));
      }
    });

    start();
    return () => {
      stopped = true;
      clearTimeout(retryTimer);
      connection.stop();
    };
  }, [join, id, key]);

  return state.key === key ? state.status : "connecting";
}

/**
 * Live monitor of one exam, for examiners and admins. onChange() runs when something changed in the
 * exam, and after every (re)connect to catch up on what happened while disconnected.
 * Returns the connection status (see useHubChannel).
 */
export function useMonitorChannel(examId, onChange) {
  return useHubChannel("WatchExam", Number(examId), { MonitorChanged: onChange }, onChange);
}

/**
 * The examiner's messages for the student's own attempt: onWarning(message), and onEnded(reason) when the
 * examiner ends the exam (also when that happened while this page was disconnected).
 */
export function useExaminerChannel(attemptId, { onWarning, onEnded }) {
  return useHubChannel("JoinAttempt", attemptId, {
    ExaminerWarning: onWarning,
    AttemptEnded: onEnded,
  });
}
