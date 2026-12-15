// Review marks the server has not confirmed yet, kept in localStorage per attempt, so a mark made
// while offline survives closing the tab and is sent when the exam page opens again.

const backupKey = (attemptId) => `examsphere.attempt.${attemptId}.marks`;

/** { [questionId]: marked } saved on this device for the attempt; empty when there is none. */
export function readMarkBackup(attemptId) {
  try {
    return JSON.parse(localStorage.getItem(backupKey(attemptId))) ?? {};
  } catch {
    return {};
  }
}

export function writeMarkBackup(attemptId, unsent) {
  try {
    if (Object.keys(unsent).length === 0) {
      localStorage.removeItem(backupKey(attemptId));
    } else {
      localStorage.setItem(backupKey(attemptId), JSON.stringify(unsent));
    }
  } catch {
    // Storage is full or blocked: the marks are still sent while the page stays open.
  }
}

/**
 * The marked question ids to show when the paper opens: the server's marks, with the marks this
 * device changed but could not send yet applied on top.
 */
export function restoreMarks(questions, unsent) {
  return new Set(
    questions
      .filter((q) =>
        Object.hasOwn(unsent, q.questionId) ? unsent[q.questionId] : q.markedForReview,
      )
      .map((q) => q.questionId),
  );
}
