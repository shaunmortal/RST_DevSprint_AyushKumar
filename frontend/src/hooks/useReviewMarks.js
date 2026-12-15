import { useCallback, useEffect, useRef, useState } from "react";

import { api } from "../api/client.js";
import { readMarkBackup, restoreMarks, writeMarkBackup } from "./markBackup.js";

const RETRY_DELAY_MS = 5000;

/**
 * Sends review marks one batch at a time, so an older batch can never overwrite a newer mark, and
 * retries until the server has them. Unsent marks are also kept on the device, so a mark made
 * offline survives closing the tab. Only the mark is sent, never the answer: the answer has its
 * own autosave, and leaving it out of the request means the two can never overwrite each other.
 */
function createMarkSender({ attemptId, restored, onClosed }) {
  let unsent = restored; // { [questionId]: marked } not confirmed by the server yet
  let timer = null;
  let chain = Promise.resolve();
  let stopped = false;

  async function sendBatch() {
    const batch = unsent;
    const answers = Object.entries(batch).map(([questionId, markedForReview]) => ({
      questionId: Number(questionId),
      markedForReview,
    }));
    if (stopped || answers.length === 0) {
      return;
    }
    try {
      await api(`/student/attempts/${attemptId}/answers`, { method: "PUT", body: { answers } });
      // Keep only the marks that were changed again while this request was running.
      unsent = Object.fromEntries(
        Object.entries(unsent).filter(([questionId, marked]) => batch[questionId] !== marked),
      );
      writeMarkBackup(attemptId, unsent);
    } catch (error) {
      if (stopped) {
        return;
      }
      if (error.status === 409) {
        // Time is over or the exam was submitted: the server no longer accepts changes.
        stopped = true;
        writeMarkBackup(attemptId, {});
        onClosed(error);
        return;
      }
      clearTimeout(timer);
      timer = setTimeout(flush, RETRY_DELAY_MS);
    }
  }

  function flush() {
    clearTimeout(timer);
    chain = chain.then(sendBatch);
  }

  return {
    set(questionId, marked) {
      if (!stopped) {
        unsent = { ...unsent, [questionId]: marked };
        writeMarkBackup(attemptId, unsent);
        flush();
      }
    },
    retry() {
      if (!stopped && Object.keys(unsent).length > 0) {
        flush();
      }
    },
    stop() {
      stopped = true;
      clearTimeout(timer);
    },
  };
}

/**
 * The questions marked for review, as a Set of question ids. A change shows at once and is saved
 * on the server, so a refresh shows the marks again. A mark is a reminder for the student only: it
 * never changes the score. onClosed(error) runs when the server refuses because the attempt is
 * finished (409).
 */
export function useReviewMarks({ attemptId, questions, onClosed }) {
  const [marked, setMarked] = useState(() => restoreMarks(questions, readMarkBackup(attemptId)));
  const senderRef = useRef(null);
  const onClosedRef = useRef(onClosed);

  useEffect(() => {
    onClosedRef.current = onClosed;
  }, [onClosed]);

  useEffect(() => {
    const sender = createMarkSender({
      attemptId,
      restored: readMarkBackup(attemptId),
      onClosed: (error) => onClosedRef.current(error),
    });
    senderRef.current = sender;
    sender.retry();
    window.addEventListener("online", sender.retry);
    return () => {
      window.removeEventListener("online", sender.retry);
      sender.stop();
    };
  }, [attemptId]);

  const setMark = useCallback((questionId, value) => {
    setMarked((current) =>
      value
        ? new Set([...current, questionId])
        : new Set([...current].filter((id) => id !== questionId)),
    );
    senderRef.current?.set(questionId, value);
  }, []);

  return { marked, setMark };
}
