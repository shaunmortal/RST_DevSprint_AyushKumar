import { useState } from "react";

import { Badge, EmptyState, ErrorAlert, Loading } from "../../components/ui.jsx";
import { useLiveMonitor } from "../../hooks/useLiveMonitor.js";
import { countLabel, formatDateTime, humanize } from "../../utils/format.js";
import CameraClipsModal from "./CameraClipsModal.jsx";
import { ATTEMPT_TONES, EVENT_GROUPS, groupTotal, REVIEW_NOTE, TIME_FORMAT } from "./labels.js";
import { AttemptActions, ExaminerActionDialog } from "./MonitorActions.jsx";

// Clips are about 30 seconds long and uploaded as each one ends, so 90 seconds without a new one
// means the video is missing (camera off, upload failing or the student offline).
const NO_VIDEO_AFTER_MS = 90_000;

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

/** An attempt in progress whose last clip (or, with no clip yet, whose start) is over 90 s old. */
function hasNoRecentVideo(row, checkedAt) {
  if (row.attemptStatus !== "InProgress") {
    return false;
  }
  const since = Date.parse(row.lastCameraClipAtUtc ?? row.startedAtUtc);
  return checkedAt.getTime() - since > NO_VIDEO_AFTER_MS;
}

function CameraCell({ row, checkedAt, onWatch }) {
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
      {hasNoRecentVideo(row, checkedAt) && <Badge tone="warning">No recent video</Badge>}
    </td>
  );
}

function MonitorTable({ rows, requireCamera, checkedAt, onWatch, onAction }) {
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
            <th>Actions</th>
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
              {showCamera && <CameraCell row={row} checkedAt={checkedAt} onWatch={onWatch} />}
              <td>
                <AttemptActions row={row} onSelect={onAction} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/**
 * Every assigned student's progress, event counts and webcam clips, with Warn and End exam actions.
 * Re-read as soon as the live connection signals a change, and every 30 seconds as a fallback.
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
            checkedAt={state.updatedAt}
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
