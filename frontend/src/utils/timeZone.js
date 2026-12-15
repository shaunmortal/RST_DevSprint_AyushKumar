// The API stores and sends every time in UTC. The app shows times, and reads the exam form's
// date-time inputs, in one zone: REACT_APP_TIME_ZONE (an IANA name such as "Asia/Kolkata") when
// it names a zone the browser knows, otherwise the browser's own zone.

const DAY_MS = 24 * 60 * 60 * 1000;
// "2026-12-16T10:00": what <input type="datetime-local"> holds, to the minute.
const INPUT_VALUE_LENGTH = 16;

function isTimeZone(name) {
  try {
    Intl.DateTimeFormat("en-US", { timeZone: name });
    return true;
  } catch {
    return false; // RangeError: not a time zone this browser knows
  }
}

/** `name` when it is a valid IANA time zone, otherwise the browser's own zone. */
export function resolveTimeZone(name) {
  return name && isTimeZone(name) ? name : new Intl.DateTimeFormat().resolvedOptions().timeZone;
}

// import.meta.env comes from Vite; Node (the unit tests) has none and uses the browser's zone.
export const TIME_ZONE = resolveTimeZone(import.meta.env?.REACT_APP_TIME_ZONE);

/** The wall-clock time in `timeZone` at the instant `utcMs`, e.g. "2026-12-16T10:00:00.000". */
function wallClock(utcMs, timeZone) {
  const format = new Intl.DateTimeFormat("en-US", {
    timeZone,
    hourCycle: "h23",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    fractionalSecondDigits: 3,
  });
  const part = Object.fromEntries(
    format.formatToParts(utcMs).map(({ type, value }) => [type, value]),
  );
  const date = `${part.year.padStart(4, "0")}-${part.month}-${part.day}`;
  return `${date}T${part.hour}:${part.minute}:${part.second}.${part.fractionalSecond}`;
}

/** How far `timeZone` is ahead of UTC at the instant `utcMs`, in milliseconds. */
function offsetMs(utcMs, timeZone) {
  return Date.parse(`${wallClock(utcMs, timeZone)}Z`) - utcMs;
}

/** UTC ISO string → value for <input type="datetime-local"> in `timeZone`; "" when empty. */
export function toZonedInputValue(utc, timeZone = TIME_ZONE) {
  return utc ? wallClock(Date.parse(utc), timeZone).slice(0, INPUT_VALUE_LENGTH) : "";
}

/**
 * <input type="datetime-local"> value in `timeZone` → Date (an invalid Date when the value is
 * empty). Each date uses the offset in force on it, so a daylight-saving change is respected. A
 * time skipped when the clocks go forward moves forward by the jump (02:30 becomes 03:30), and a
 * time that happens twice when they go back means the first one: the browser's own rules.
 */
export function fromZonedInputValue(value, timeZone = TIME_ZONE) {
  const wallMs = Date.parse(`${value}Z`); // the typed time read as if it were UTC
  if (Number.isNaN(wallMs)) {
    return new Date(Number.NaN);
  }
  // No zone is more than 14 hours from UTC, so the offsets in force a day before and a day after
  // are the only ones that can apply. The one from before the change wins when both fit or neither.
  const candidates = [-DAY_MS, DAY_MS].map((shift) => wallMs - offsetMs(wallMs + shift, timeZone));
  const fitting = candidates.find((utcMs) => wallMs - utcMs === offsetMs(utcMs, timeZone));
  return new Date(fitting ?? candidates[0]);
}
