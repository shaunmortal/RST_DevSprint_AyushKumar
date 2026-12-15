import { useState } from "react";

import { Badge, EmptyState, ErrorAlert, Loading } from "../../components/ui.jsx";
import { useLiveMonitor } from "../../hooks/useLiveMonitor.js";
import { countLabel, formatDateTime } from "../../utils/format.js";
import CameraClipsModal from "./CameraClipsModal.jsx";
import {
  ATTEMPT_TONES,
  attemptStatusLabel,
  CAMERA_CHECK_TYPES,
  EVENT_GROUPS,
  EVENT_LABELS,
  groupTotal,
  REVIEW_NOTE,
  REVIEW_TONES,
  TIME_FORMAT,
} from "./labels.js";
import { AttemptActions, ExaminerActionDialog } from "./MonitorActions.jsx";

// Clips are about 30 seconds long and uploaded as each one ends, so 90 seconds without a new one
// means the video is missing (camera off, upload failing or the student offline).
const NO_VIDEO_AFTER_MS = 90_000;
const REVIEW_RANK = { None: 0, Low: 1, Medium: 2, High: 3 };
// Columns only a camera exam can fill: the camera, microphone and voice checks run only there.
const CAMERA_ONLY_GROUPS = new Set(["camera", "voice"]);

const CHANNEL_BADGES = {
  connecting: ["Connecting...", "muted", "Refreshing every 30 seconds"],
  live: ["Live", "success", "Updates as students work"],
  reconnecting: [
    "Reconnecting...",
    "warning",
    "Refreshing every 30 seconds until the connection is back",
  ],
  unavailable: ["Live updates off", "muted", "Refreshing every 30 seconds"],
};

function MonitorStatus({ channel, updatedAt }) {
  const [label, tone, detail] = CHANNEL_BADGES[channel];
  return (
    <p className="row muted small">
      <output>
        <Badge tone={tone}>{label}</Badge>
      </output>
      {detail}
      {updatedAt && ` · Last updated ${TIME_FORMAT.format(updatedAt)}`}
    </p>
  );
}

function EventCount({ value }) {
  return value > 0 ? <Badge tone="warning">{value}</Badge> : <span className="muted">0</span>;
}

function progressText(row) {
  if (row.submittedAtUtc) {
    const verb = row.attemptStatus === "EndedByExaminer" ? "Ended" : "Submitted";
    return `${verb} ${formatDateTime(row.submittedAtUtc)}`;
  }
  return row.deadlineUtc ? `Time ends ${formatDateTime(row.deadlineUtc)}` : "—";
}

/**
 * An attempt in progress whose last clip arrived (or, with no clip yet, which started) over 90 s ago.
 * These times all come from the server clock, so a wrong clock on the student's or the examiner's
 * device cannot hide a stopped camera or flag a working one.
 */
function hasNoRecentVideo(row) {
  if (row.attemptStatus !== "InProgress") {
    return false;
  }
  const since = Date.parse(row.lastCameraClipAtUtc ?? row.startedAtUtc);
  return Date.parse(row.serverNowUtc) - since > NO_VIDEO_AFTER_MS;
}

const IDENTITY_PHOTO_TOTAL = 3;

function CameraCell({ row, onWatch }) {
  return (
    <td className="small">
      <div className="row">
        {countLabel(row.cameraClipCount, "clip")}
        <button
          type="button"
          className="btn btn-sm"
          disabled={row.cameraClipCount === 0 && row.identityPhotoCount === 0}
          aria-label={`Watch ${row.studentName}'s camera clips`}
          onClick={() => onWatch(row)}
        >
          Watch
        </button>
      </div>
      <div className={row.identityPhotoCount > 0 ? undefined : "muted"}>
        {row.identityPhotoCount > 0
          ? `Photos: ${row.identityPhotoCount}/${IDENTITY_PHOTO_TOTAL}`
          : "No photos"}
      </div>
      {row.lastCameraClipAtUtc && (
        <div className="muted">Last {TIME_FORMAT.format(new Date(row.lastCameraClipAtUtc))}</div>
      )}
      {hasNoRecentVideo(row) && <Badge tone="warning">No recent video</Badge>}
    </td>
  );
}

/** What the face and phone checks and the AI review recorded, most serious first (voice has its own column). */
function FaceCell({ counts }) {
  const seen = CAMERA_CHECK_TYPES.filter((type) => counts[type] > 0);
  return (
    <td className="small face-counts">
      {seen.length === 0 && <span className="muted">None</span>}
      {seen.map((type) => (
        <div key={type}>
          {EVENT_LABELS[type]}: <strong>{counts[type]}</strong>
        </div>
      ))}
    </td>
  );
}

/** The server's review priority, with the event types that weighed most under it. */
function ReviewCell({ row }) {
  if (row.reviewPriority === "None") {
    return <td className="muted">—</td>;
  }
  return (
    <td className="small">
      <Badge tone={REVIEW_TONES[row.reviewPriority]}>{row.reviewPriority}</Badge>
      {row.reviewReasons.map((type) => (
        <div key={type} className="muted review-reason">
          {EVENT_LABELS[type] ?? type} ({row.eventCounts[type]})
        </div>
      ))}
    </td>
  );
}

function MonitorTable({ rows, requireCamera, onWatch, onAction }) {
  const [byReview, setByReview] = useState(false);
  const showCamera = requireCamera || rows.some((row) => row.cameraClipCount > 0);
  const groups = showCamera
    ? EVENT_GROUPS
    : EVENT_GROUPS.filter((group) => !CAMERA_ONLY_GROUPS.has(group.key));
  // A stable sort: students with the same priority stay in name order.
  const shownRows = byReview
    ? rows.toSorted((a, b) => REVIEW_RANK[b.reviewPriority] - REVIEW_RANK[a.reviewPriority])
    : rows;
  return (
    <div className="table-wrap">
      <table className="table">
        <thead>
          <tr>
            <th>Student</th>
            <th>Status</th>
            <th aria-sort={byReview ? "descending" : undefined}>
              <button
                type="button"
                className="th-sort"
                title="Sort by review priority, highest first"
                onClick={() => setByReview((sorted) => !sorted)}
              >
                Review{byReview && <span aria-hidden="true"> ↓</span>}
              </button>
            </th>
            <th className="num">Answered</th>
            <th>Time</th>
            {showCamera && <th>Face / phone / AI</th>}
            {showCamera && <th>Camera</th>}
            <th>Actions</th>
            {groups.map((group) => (
              <th key={group.key} className="num">
                {group.label}
              </th>
            ))}
            <th>Last event</th>
          </tr>
        </thead>
        <tbody>
          {shownRows.map((row) => (
            <tr key={row.studentId}>
              <td>
                {row.studentName}
                <div className="muted small">{row.studentEmail}</div>
              </td>
              <td>
                {row.attemptStatus ? (
                  <Badge tone={ATTEMPT_TONES[row.attemptStatus]}>
                    {attemptStatusLabel(row.attemptStatus)}
                  </Badge>
                ) : (
                  <Badge tone="muted">Not started</Badge>
                )}
              </td>
              <ReviewCell row={row} />
              <td className="num">
                {row.answeredCount} / {row.questionCount}
              </td>
              <td className="small">{progressText(row)}</td>
              {showCamera && <FaceCell counts={row.eventCounts} />}
              {showCamera && <CameraCell row={row} onWatch={onWatch} />}
              <td>
                <AttemptActions row={row} onSelect={onAction} />
              </td>
              {groups.map((group) => (
                <td key={group.key} className="num">
                  <EventCount value={groupTotal(row.eventCounts, group)} />
                </td>
              ))}
              <td className="small">{formatDateTime(row.lastEventAtUtc)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/**
 * Every assigned student's progress, review priority, event counts, face and phone checks and
 * webcam clips, with Warn and End exam actions. Re-read as soon as the live connection signals a
 * change, and every 30 seconds as a fallback.
 */
export default function LiveMonitorTab({ examId, requireCamera }) {
  const { channel, refresh, ...state } = useLiveMonitor(examId);
  const [watching, setWatching] = useState(null);
  const [action, setAction] = useState(null);

  if (!state.rows && !state.error) {
    return <Loading />;
  }
  return (
    <>
      <MonitorStatus channel={channel} updatedAt={state.updatedAt} />
      <ErrorAlert error={state.error} />
      <p className="alert alert-info">{REVIEW_NOTE}</p>
      {state.rows &&
        (state.rows.length === 0 ? (
          <EmptyState title="No students assigned" />
        ) : (
          <MonitorTable
            rows={state.rows}
            requireCamera={requireCamera}
            onWatch={setWatching}
            onAction={setAction}
          />
        ))}
      {watching && (
        <CameraClipsModal
          attemptId={watching.attemptId}
          studentName={watching.studentName}
          onClose={() => setWatching(null)}
        />
      )}
      {action && (
        <ExaminerActionDialog action={action} onClose={() => setAction(null)} onDone={refresh} />
      )}
    </>
  );
}
