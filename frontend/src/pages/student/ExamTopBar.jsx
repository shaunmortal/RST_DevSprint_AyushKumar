import { useAuth } from "../../auth/authContext.js";

const WARNING_REMAINING_MS = 5 * 60 * 1000;
const DANGER_REMAINING_MS = 60 * 1000;
const SECONDS_PER_HOUR = 3600;
const SECONDS_PER_MINUTE = 60;

const SAVE_STATUS_TEXT = {
  saved: "All answers saved",
  pending: "Saving...",
  saving: "Saving...",
  offline: "Offline – answers kept on this device, will retry",
  failed: "Could not save – answers kept on this device, will retry",
};

function timerTone(remainingMs) {
  if (remainingMs <= DANGER_REMAINING_MS) {
    return "danger";
  }
  return remainingMs <= WARNING_REMAINING_MS ? "warning" : "";
}

/** "00:29:41": hours, minutes and seconds with two digits each, like the clock of a CBT portal. */
function formatClock(remainingMs) {
  const seconds = Math.max(0, Math.floor(remainingMs / 1000));
  return [
    Math.floor(seconds / SECONDS_PER_HOUR),
    Math.floor((seconds % SECONDS_PER_HOUR) / SECONDS_PER_MINUTE),
    seconds % SECONDS_PER_MINUTE,
  ]
    .map((part) => String(part).padStart(2, "0"))
    .join(":");
}

/** The CBT header: the exam with its save status, the logged-in candidate and the time left. */
export function ExamTopBar({ title, saveStatus, remainingMs }) {
  const { user } = useAuth();
  return (
    <header className="cbt-topbar">
      <div className="cbt-exam-name">
        <h1>{title}</h1>
        <output className={`save-status ${saveStatus}`}>{SAVE_STATUS_TEXT[saveStatus]}</output>
      </div>
      <div className="cbt-candidate">
        <span className="cbt-caption">Candidate</span>
        <strong>{user.fullName}</strong>
      </div>
      <div className={`cbt-timer ${timerTone(remainingMs)}`} role="timer">
        <span className="cbt-caption">Time Left</span>
        <strong>{formatClock(remainingMs)}</strong>
      </div>
    </header>
  );
}
