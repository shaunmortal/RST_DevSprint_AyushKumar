// The API sends and receives UTC. Everything is shown in the configured time zone (see
// timeZone.js), and dates name that zone (e.g. "GMT+5:30") so nobody has to guess which clock a
// time is on.

import { TIME_ZONE } from "./timeZone.js";

const dateTimeFormat = new Intl.DateTimeFormat(undefined, {
  day: "numeric",
  month: "short",
  year: "numeric",
  hour: "numeric",
  minute: "2-digit",
  timeZoneName: "short",
  timeZone: TIME_ZONE,
});

const timeFormat = new Intl.DateTimeFormat(undefined, {
  hour: "numeric",
  minute: "2-digit",
  timeZone: TIME_ZONE,
});

export function formatDateTime(utc) {
  return utc ? dateTimeFormat.format(new Date(utc)) : "—";
}

/** Clock time only, e.g. "11:00 AM". */
export function formatTime(utc) {
  return utc ? timeFormat.format(new Date(utc)) : "—";
}

/** Seconds → "1:05:09" or "05:09". */
export function formatCountdown(totalSeconds) {
  const seconds = Math.max(0, Math.floor(totalSeconds));
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  const rest = seconds % 60;
  const mmss = `${String(minutes).padStart(2, "0")}:${String(rest).padStart(2, "0")}`;
  return hours > 0 ? `${hours}:${mmss}` : mmss;
}

export function formatPercent(value) {
  return value === null || value === undefined ? "—" : `${Number(value).toFixed(2)}%`;
}

/** Splits "TabHidden" → "Tab Hidden" for display. */
export function humanize(text) {
  return text ? text.replace(/([a-z])([A-Z])/g, "$1 $2") : "";
}

/** "1 tab switch", "2 tab switches". */
export function countLabel(count, singular, plural = `${singular}s`) {
  return `${count} ${count === 1 ? singular : plural}`;
}

function penaltyText(penalty) {
  return penalty > 0 ? `loses ${countLabel(penalty, "mark")}` : "gets zero marks";
}

/** "A wrong answer loses 1 mark; an unanswered question gets zero marks." for an exam. */
export function markingRulesText({ wrongAnswerPenalty, unansweredPenalty }) {
  return `A wrong answer ${penaltyText(wrongAnswerPenalty)}; an unanswered question ${penaltyText(unansweredPenalty)}.`;
}
