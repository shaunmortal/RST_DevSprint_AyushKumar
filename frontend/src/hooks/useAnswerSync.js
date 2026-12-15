import { useCallback, useEffect, useRef, useState } from "react";

import { api } from "../api/client.js";

const SAVE_DELAY_MS = 800;
const RETRY_DELAY_MS = 5000;

/** An answer is a selected option id; null (or missing) means not answered. */
export const isAnswered = (optionId) => (optionId ?? null) !== null;

const backupKey = (attemptId) => `examsphere.attempt.${attemptId}.pending`;

function writeBackup(attemptId, pending) {
  try {
    if (Object.keys(pending).length === 0) {
      localStorage.removeItem(backupKey(attemptId));
    } else {
      localStorage.setItem(backupKey(attemptId), JSON.stringify(pending));
    }
  } catch {
    // Storage is full or blocked (e.g. private mode): the answers are still sent to the server,
    // only the copy kept on this device is skipped.
  }
}

/**
 * Answers kept on this device but not yet confirmed by the server: { [questionId]: optionId | null }.
 * Only entries that match this attempt's questions and options are trusted.
 */
function readBackup(attemptId, questions) {
  let backup;
  try {
    backup = JSON.parse(localStorage.getItem(backupKey(attemptId))) ?? {};
  } catch {
    return {}; // A damaged backup cannot be trusted; the answers saved on the server are used.
  }
  return Object.fromEntries(
    questions.flatMap(({ questionId, options }) => {
      const optionId = backup[questionId];
      const valid = optionId === null || options.some((option) => option.id === optionId);
      return valid ? [[questionId, optionId]] : [];
    }),
  );
}

/**
 * Saves pending answers one batch at a time (so an older batch can never overwrite a newer
 * answer) and keeps them in localStorage until the server confirms them.
 */
function createSaveQueue({ attemptId, pending: restored, onStatus, onSaved, onClosed }) {
  let pending = restored;
  let timer = null;
  let chain = Promise.resolve();
  let stopped = false;
  // The last save could not reach the server. Retries and new answers do not prove the
  // connection is back, so the status stays "offline" until a save succeeds.
  let unreachable = false;

  const countPending = () => Object.keys(pending).length;
  const hasPending = () => countPending() > 0;
  const report = (status) =>
    onStatus({ status: unreachable ? "offline" : status, pendingCount: countPending() });

  function schedule(delayMs) {
    clearTimeout(timer);
    timer = setTimeout(flush, delayMs);
  }

  function handleFailure(error) {
    if (error.status === 409) {
      // Time is over or the exam was already submitted: the server no longer accepts answers.
      stopped = true;
      clearTimeout(timer);
      onClosed(error);
      return;
    }
    unreachable = error.status === 0;
    report(unreachable ? "offline" : "failed");
    schedule(RETRY_DELAY_MS);
  }

  async function sendBatch() {
    const batch = pending;
    const answers = Object.entries(batch).map(([questionId, selectedOptionId]) => ({
      questionId: Number(questionId),
      selectedOptionId,
    }));
    if (stopped || answers.length === 0) {
      return;
    }
    report("saving");
    try {
      const response = await api(`/student/attempts/${attemptId}/answers`, {
        method: "PUT",
        body: { answers },
      });
      if (stopped) {
        return;
      }
      unreachable = false;
      // Keep only the answers that were changed again while this request was running.
      pending = Object.fromEntries(
        Object.entries(pending).filter(([questionId, value]) => batch[questionId] !== value),
      );
      writeBackup(attemptId, pending);
      onSaved(response);
      report(hasPending() ? "pending" : "saved");
    } catch (error) {
      if (!stopped) {
        handleFailure(error);
      }
    }
  }

  function flush() {
    clearTimeout(timer);
    chain = chain.then(sendBatch);
    return chain;
  }

  return {
    set(questionId, optionId) {
      if (stopped) {
        return;
      }
      pending = { ...pending, [questionId]: optionId };
      writeBackup(attemptId, pending);
      report("pending");
      schedule(SAVE_DELAY_MS);
    },
    flush,
    countPending,
    retry() {
      if (!stopped && hasPending()) {
        schedule(0);
      }
    },
    stop() {
      stopped = true;
      clearTimeout(timer);
    },
  };
}

/**
 * Answers of one attempt. A change is stored on this device first, then saved to the server in a
 * debounced batch; failures are retried every few seconds and when the connection comes back.
 * After a refresh, answers that never reached the server are restored from the device and sent.
 *
 * status: "saved" | "pending" | "saving" | "offline" | "failed" ("offline" lasts until a save
 * reaches the server again); pendingCount: answers kept on this device that the server has not
 * confirmed yet.
 * onClosed(error) runs when the server refuses answers because the attempt is finished (409).
 */
export function useAnswerSync({ attemptId, questions, onSaved, onClosed }) {
  const [answers, setAnswers] = useState(() => ({
    ...Object.fromEntries(questions.map((q) => [q.questionId, q.selectedOptionId])),
    ...readBackup(attemptId, questions),
  }));
  const [saveState, setSaveState] = useState(() => ({
    status: "saved",
    pendingCount: Object.keys(readBackup(attemptId, questions)).length,
  }));
  const queueRef = useRef(null);
  const callbacksRef = useRef({ onSaved, onClosed });

  useEffect(() => {
    callbacksRef.current = { onSaved, onClosed };
  }, [onSaved, onClosed]);

  useEffect(() => {
    const queue = createSaveQueue({
      attemptId,
      pending: readBackup(attemptId, questions),
      onStatus: setSaveState,
      onSaved: (response) => callbacksRef.current.onSaved(response),
      onClosed: (error) => callbacksRef.current.onClosed(error),
    });
    queueRef.current = queue;
    queue.retry(); // sends answers restored from this device, if any
    window.addEventListener("online", queue.retry);
    return () => {
      window.removeEventListener("online", queue.retry);
      queue.stop();
    };
  }, [attemptId, questions]);

  const selectAnswer = useCallback((questionId, optionId) => {
    setAnswers((current) => ({ ...current, [questionId]: optionId }));
    queueRef.current?.set(questionId, optionId);
  }, []);

  /** Sends pending answers now; resolves when that save has finished (or failed). */
  const flush = useCallback(() => queueRef.current?.flush(), []);
  /** Answers not confirmed by the server yet, counted right now (not at the last render). */
  const countPending = useCallback(() => queueRef.current?.countPending() ?? 0, []);

  /** The attempt is finished: stop saving and forget this device's backup. */
  const discard = useCallback(() => {
    queueRef.current?.stop();
    localStorage.removeItem(backupKey(attemptId));
  }, [attemptId]);

  return { answers, ...saveState, selectAnswer, flush, countPending, discard };
}
