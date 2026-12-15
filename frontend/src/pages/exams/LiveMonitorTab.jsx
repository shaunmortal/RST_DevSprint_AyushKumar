import { useEffect, useState } from "react";

import { api } from "../../api/client.js";
import { Badge, EmptyState, ErrorAlert, Loading } from "../../components/ui.jsx";
import { countLabel, formatDateTime, humanize } from "../../utils/format.js";
import CameraClipsModal from "./CameraClipsModal.jsx";
import {
  ATTEMPT_TONES,
  EVENT_GROUPS,
  EVENT_LABELS,
  FACE_EVENT_TYPES,
  groupTotal,
  REVIEW_NOTE,
  REVIEW_TONES,
  TIME_FORMAT,
} from "./labels.js";

const REFRESH_MS = 10_000;
// Clips are about 30 seconds long and uploaded as each one ends, so 90 seconds without a new one
// means the video is missing (camera off, upload failing or the student offline).
const NO_VIDEO_AFTER_MS = 90_000;
const REVIEW_RANK = { None: 0, Low: 1, Medium: 2, High: 3 };

function EventCount({ value }) {
  return value > 0 ? <Badge tone="warning">{value}</Badge> : <span className="muted">0</span>;
}

function progressText(row) {
  if (row.submittedAtUtc) {
    return `Submitted ${formatDateTime(row.submittedAtUtc)}`;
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

/** What the face, phone and voice checks recorded, most serious first. */
function FaceCell({ counts }) {
  const seen = FACE_EVENT_TYPES.filter((type) => counts[type] > 0);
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

/** The server's review priority, with the event types that weighed most as the tooltip. */
function ReviewCell({ row }) {
  if (row.reviewPriority === "None") {
    return <td className="muted">—</td>;
  }
  const reasons = row.reviewReasons
    .map((type) => `${EVENT_LABELS[type] ?? type} (${row.eventCounts[type]})`)
    .join(", ");
  return (
    <td title={`Weighed most: ${reasons}`}>
      <Badge tone={REVIEW_TONES[row.reviewPriority]}>{row.reviewPriority}</Badge>
    </td>
  );
}

function MonitorTable({ rows, requireCamera, onWatch }) {
  const [byReview, setByReview] = useState(false);
  const showCamera = requireCamera || rows.some((row) => row.cameraClipCount > 0);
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
            {EVENT_GROUPS.map((group) => (
              <th key={group.key} className="num">
                {group.label}
              </th>
            ))}
            <th>Last event</th>
            {showCamera && <th>Face / phone / voice</th>}
            {showCamera && <th>Camera</th>}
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
                    {humanize(row.attemptStatus)}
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
              {EVENT_GROUPS.map((group) => (
                <td key={group.key} className="num">
                  <EventCount value={groupTotal(row.eventCounts, group)} />
                </td>
              ))}
              <td className="small">{formatDateTime(row.lastEventAtUtc)}</td>
              {showCamera && <FaceCell counts={row.eventCounts} />}
              {showCamera && <CameraCell row={row} onWatch={onWatch} />}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/**
 * Every assigned student's progress, review priority, event counts, face and phone checks and
 * webcam clips, refreshed every 10 seconds while open.
 */
export default function LiveMonitorTab({ examId, requireCamera }) {
  const [state, setState] = useState({ rows: null, error: null, updatedAt: null });
  const [watching, setWatching] = useState(null);

  useEffect(() => {
    const controller = new AbortController();
    function load() {
      api(`/monitoring/exams/${examId}`, { signal: controller.signal })
        .then((rows) => setState({ rows, error: null, updatedAt: new Date() }))
        .catch((error) => {
          if (error.name !== "AbortError") {
            // Keep the last rows on screen; the next refresh may succeed.
            setState((previous) => ({ ...previous, error }));
          }
        });
    }
    load();
    const timer = setInterval(load, REFRESH_MS);
    return () => {
      clearInterval(timer);
      controller.abort();
    };
  }, [examId]);

  if (!state.rows && !state.error) {
    return <Loading />;
  }
  return (
    <>
      <p className="muted small">
        Refreshes every 10 seconds
        {state.updatedAt && ` · Last updated ${TIME_FORMAT.format(state.updatedAt)}`}
      </p>
      <ErrorAlert error={state.error} />
      <p className="alert alert-info">{REVIEW_NOTE}</p>
      {state.rows &&
        (state.rows.length === 0 ? (
          <EmptyState title="No students assigned" />
        ) : (
          <MonitorTable rows={state.rows} requireCamera={requireCamera} onWatch={setWatching} />
        ))}
      {watching && (
        <CameraClipsModal
          attemptId={watching.attemptId}
          studentName={watching.studentName}
          onClose={() => setWatching(null)}
        />
      )}
    </>
  );
}
