import { useEffect, useState } from "react";

import { api } from "../../api/client.js";
import { Badge, EmptyState, ErrorAlert, Loading } from "../../components/ui.jsx";
import { countLabel, formatDateTime, humanize } from "../../utils/format.js";
import CameraClipsModal from "./CameraClipsModal.jsx";
import { ATTEMPT_TONES, EVENT_GROUPS, groupTotal, REVIEW_NOTE, TIME_FORMAT } from "./labels.js";

const REFRESH_MS = 10_000;
// Clips are about 30 seconds long and uploaded as each one ends, so 90 seconds without a new one
// means the video is missing (camera off, upload failing or the student offline).
const NO_VIDEO_AFTER_MS = 90_000;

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

function CameraCell({ row, onWatch }) {
  return (
    <td className="small">
      <div className="row">
        {countLabel(row.cameraClipCount, "clip")}
        <button
          type="button"
          className="btn btn-sm"
          disabled={row.cameraClipCount === 0}
          aria-label={`Watch ${row.studentName}'s camera clips`}
          onClick={() => onWatch(row)}
        >
          Watch
        </button>
      </div>
      {row.lastCameraClipAtUtc && (
        <div className="muted">Last {TIME_FORMAT.format(new Date(row.lastCameraClipAtUtc))}</div>
      )}
      {hasNoRecentVideo(row) && <Badge tone="warning">No recent video</Badge>}
    </td>
  );
}

function MonitorTable({ rows, requireCamera, onWatch }) {
  const showCamera = requireCamera || rows.some((row) => row.cameraClipCount > 0);
  return (
    <div className="table-wrap">
      <table className="table">
        <thead>
          <tr>
            <th>Student</th>
            <th>Status</th>
            <th className="num">Answered</th>
            <th>Time</th>
            {EVENT_GROUPS.map((group) => (
              <th key={group.key} className="num">
                {group.label}
              </th>
            ))}
            <th>Last event</th>
            {showCamera && <th>Camera</th>}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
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
              {showCamera && <CameraCell row={row} onWatch={onWatch} />}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/**
 * Every assigned student's progress, event counts and webcam clips, refreshed every 10 seconds
 * while open.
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
