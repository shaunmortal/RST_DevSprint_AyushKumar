import { useCallback, useEffect, useState } from "react";

const storageKey = (attemptId) => `examsphere.attempt.${attemptId}.visited`;

/** Question ids seen before a reload of this tab. Anything unreadable starts the list again. */
function readVisited(attemptId) {
  try {
    const ids = JSON.parse(sessionStorage.getItem(storageKey(attemptId)));
    return Array.isArray(ids) ? ids.filter(Number.isInteger) : [];
  } catch {
    return [];
  }
}

/**
 * The questions the student has seen, for the "Not Visited" state of the question palette. Kept
 * in sessionStorage for this tab, so a reload keeps it. `firstQuestionId` is on screen at once.
 */
export function useVisitedQuestions(attemptId, firstQuestionId) {
  const [visited, setVisited] = useState(
    () => new Set([...readVisited(attemptId), firstQuestionId]),
  );

  useEffect(() => {
    try {
      sessionStorage.setItem(storageKey(attemptId), JSON.stringify([...visited]));
    } catch {
      // Storage is full or blocked: the palette still works, only a reload forgets the visits.
    }
  }, [attemptId, visited]);

  const visit = useCallback((questionId) => {
    setVisited((current) =>
      current.has(questionId) ? current : new Set([...current, questionId]),
    );
  }, []);

  return { visited, visit };
}
