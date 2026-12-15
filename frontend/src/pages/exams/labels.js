// Display labels and small helpers shared by the exam, results and activity pages.

import { humanize } from "../../utils/format.js";
import { TIME_ZONE } from "../../utils/timeZone.js";

export const EVENT_LABELS = {
  TabHidden: "Tab switch",
  WindowBlur: "Focus lost",
  FullscreenExit: "Fullscreen exit",
  Copy: "Copy",
  Cut: "Cut",
  Paste: "Paste",
  ContextMenu: "Right-click menu",
  CameraOff: "Camera off",
  ConnectionLost: "Connection lost",
  PaperTampered: "Paper tampered",
  FaceMissing: "Face not visible",
  MultipleFaces: "More than one person",
  LookingAway: "Looking away",
  PhoneDetected: "Phone in view",
  FaceCheckOff: "Face check off",
  ExaminerWarning: "Examiner warning",
  ExaminerEndedAttempt: "Ended by examiner",
  AiFlag: "AI review flag",
  VoiceDetected: "Voice heard",
  MicrophoneOff: "Microphone off",
};

/**
 * Events from the camera and microphone checks (the browser's face, phone and voice checks and the
 * server's AI review), listed together in the live monitor, most serious first.
 */
export const FACE_EVENT_TYPES = [
  "AiFlag",
  "PhoneDetected",
  "MultipleFaces",
  "VoiceDetected",
  "FaceMissing",
  "LookingAway",
  "FaceCheckOff",
];

/** Badge tones for the server's review priority, lowest first. */
export const REVIEW_TONES = { None: "muted", Low: "info", Medium: "warning", High: "danger" };

/** Event types counted together in the monitor columns, the summary tiles and the dashboard. */
export const EVENT_GROUPS = [
  { key: "tab", label: "Tab switches", types: ["TabHidden"] },
  { key: "blur", label: "Focus lost", types: ["WindowBlur"] },
  { key: "fullscreen", label: "Fullscreen exits", types: ["FullscreenExit"] },
  { key: "clipboard", label: "Copy / cut / paste", types: ["Copy", "Cut", "Paste"] },
  { key: "menu", label: "Right-click", types: ["ContextMenu"] },
  { key: "camera", label: "Camera / mic off", types: ["CameraOff", "MicrophoneOff"] },
  { key: "voice", label: "Voice heard", types: ["VoiceDetected"] },
  { key: "connection", label: "Connection lost", types: ["ConnectionLost"] },
  { key: "tamper", label: "Paper tampered", types: ["PaperTampered"] },
];

/** The camera and AI check events that no EVENT_GROUPS entry counts, for their own summary tiles. */
export const CAMERA_CHECK_TYPES = FACE_EVENT_TYPES.filter(
  (type) => !EVENT_GROUPS.some((group) => group.types.includes(type)),
);

export const ATTEMPT_TONES = {
  InProgress: "info",
  Submitted: "success",
  AutoSubmitted: "warning",
  EndedByExaminer: "danger",
};

/** Badge text and tone of a finished attempt, as students see it. */
export const FINISHED_ATTEMPT_BADGES = {
  Submitted: ["Submitted", "success"],
  AutoSubmitted: ["Auto-submitted", "warning"],
  EndedByExaminer: ["Ended by examiner", "danger"],
};

/** The words for an attempt status, the same on the examiner and student screens. */
export function attemptStatusLabel(status) {
  return FINISHED_ATTEMPT_BADGES[status]?.[0] ?? humanize(status);
}

export const DIFFICULTY_TONES = { Easy: "success", Medium: "warning", Hard: "danger" };

/** Time of day with seconds ("10:42:30 AM") for the live monitor and camera clips. */
export const TIME_FORMAT = new Intl.DateTimeFormat(undefined, {
  timeStyle: "medium",
  timeZone: TIME_ZONE,
});

// GET /monitoring/logs returns at most this many events per request (newest first).
export const MAX_LOGS = 1000;

export const REVIEW_NOTE =
  "Monitoring is best-effort. Browser events, face, phone and voice checks, AI review flags and the review priority are review signals only: they never change marks and do not prove cheating.";

/** { TabHidden: 2, Copy: 1, ... } from a list of activity logs. */
export function countByType(logs) {
  const counts = {};
  for (const log of logs) {
    counts[log.eventType] = (counts[log.eventType] ?? 0) + 1;
  }
  return counts;
}

/** Sum of the counts of every event type in the group. */
export function groupTotal(counts, group) {
  return group.types.reduce((sum, type) => sum + (counts[type] ?? 0), 0);
}
