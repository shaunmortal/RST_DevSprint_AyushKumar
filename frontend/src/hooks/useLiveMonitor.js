import { useCallback, useEffect, useRef, useState } from "react";

import { api } from "../api/client.js";
import { useMonitorChannel } from "./useMonitorHub.js";

// Changes arrive over the live connection; polling is only the fallback for when it is down.
const FALLBACK_REFRESH_MS = 30_000;
// A busy exam can signal many times a second; re-reading the table once a second is enough.
const MIN_REFRESH_GAP_MS = 1000;

/**
 * Runs `load` (a function returning a promise) on request: at once, or when the previous load has
 * finished and `minGapMs` have passed since it started. Requests made in between become one load,
 * so a burst of signals never piles up requests or applies an older response over a newer one.
 */
function createRefresher(load, minGapMs) {
  let timer = null;
  let running = false;
  let requestedAgain = false;
  let lastStart = -Infinity;
  let stopped = false;

  function run() {
    timer = null;
    running = true;
    requestedAgain = false;
    lastStart = performance.now();
    load().finally(() => {
      running = false;
      if (requestedAgain) {
        request();
      }
    });
  }

  function request() {
    if (stopped || timer !== null) {
      return;
    }
    if (running) {
      requestedAgain = true;
      return;
    }
    timer = setTimeout(run, Math.max(0, lastStart + minGapMs - performance.now()));
  }

  return {
    request,
    stop() {
      stopped = true;
      clearTimeout(timer);
    },
  };
}

/**
 * The live monitor rows of one exam (GET /monitoring/exams/{examId}), re-read when the hub signals a
 * change and every 30 seconds as a fallback. Returns { rows, error, updatedAt, channel, refresh }:
 * `channel` is the live connection status, `refresh()` asks for a re-read (e.g. after an action).
 */
export function useLiveMonitor(examId) {
  const [state, setState] = useState({ rows: null, error: null, updatedAt: null });
  const refreshRef = useRef(null);
  const refresh = useCallback(() => refreshRef.current?.(), []);
  const channel = useMonitorChannel(examId, refresh);

  useEffect(() => {
    const controller = new AbortController();
    const refresher = createRefresher(
      () =>
        api(`/monitoring/exams/${examId}`, { signal: controller.signal })
          .then((rows) => setState({ rows, error: null, updatedAt: new Date() }))
          .catch((error) => {
            if (error.name !== "AbortError") {
              // Keep the last rows on screen; the next refresh may succeed.
              setState((previous) => ({ ...previous, error }));
            }
          }),
      MIN_REFRESH_GAP_MS,
    );
    refreshRef.current = refresher.request;
    refresher.request();
    const timer = setInterval(refresher.request, FALLBACK_REFRESH_MS);
    return () => {
      clearInterval(timer);
      refresher.stop();
      controller.abort();
      refreshRef.current = null;
    };
  }, [examId]);

  return { ...state, channel, refresh };
}
