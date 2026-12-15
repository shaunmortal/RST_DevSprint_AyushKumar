// The five question states of a computer-based test (CBT) screen, as on national entrance exam
// portals. Pure functions, so they are easy to unit test. Each state is also a CSS class suffix.

/** In the order of the legend. */
export const QUESTION_STATES = [
  "not-visited",
  "not-answered",
  "answered",
  "marked",
  "answered-marked",
];

/** In the order of the exam summary shown before submitting. */
export const SUMMARY_ORDER = [
  "answered",
  "not-answered",
  "marked",
  "answered-marked",
  "not-visited",
];

export const STATE_LABELS = {
  "not-visited": "Not Visited",
  "not-answered": "Not Answered",
  answered: "Answered",
  marked: "Marked for Review",
  "answered-marked": "Answered & Marked for Review",
};

// Read by screen readers after "Question 3, ".
const SPOKEN_STATES = {
  "not-visited": "not visited",
  "not-answered": "not answered",
  answered: "answered",
  marked: "not answered, marked for review",
  "answered-marked": "answered, marked for review",
};

/**
 * A mark shows whether or not the question is answered. Otherwise an answer wins over the visit,
 * so a question answered before a reload on another device still shows as answered.
 */
export function questionState({ answered, marked, visited }) {
  if (marked) {
    return answered ? "answered-marked" : "marked";
  }
  if (answered) {
    return "answered";
  }
  return visited ? "not-answered" : "not-visited";
}

/** How many questions are in each state, with every state present. */
export function countStates(states) {
  return Object.fromEntries(
    QUESTION_STATES.map((state) => [state, states.filter((each) => each === state).length]),
  );
}

/** The accessible name of a palette button, e.g. "Question 3, answered, marked for review". */
export function paletteLabel(number, state) {
  return `Question ${number}, ${SPOKEN_STATES[state]}`;
}
