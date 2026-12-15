import { useEffect, useState } from "react";

import { api } from "../../api/client.js";
import { Badge, EmptyState, ErrorAlert, Loading } from "../../components/ui.jsx";
import { formatDateTime, humanize } from "../../utils/format.js";
import { ATTEMPT_TONES, EVENT_GROUPS, groupTotal, REVIEW_NOTE } from "./labels.js";

const REFRESH_MS = 10_000;
const timeFormat = new Intl.DateTimeFormat(undefined, { timeStyle: "medium" });

function EventCount({ value }) {
  return value > 0 ? <Badge tone="warning">{value}</Badge> : <span className="muted">0</span>;
}

function progressText(row) {
  if (row.submittedAtUtc) {
    return `Submitted ${formatDateTime(row.submittedAtUtc)}`;
  }
  return row.deadlineUtc ? `Time ends ${formatDateTime(row.deadlineUtc)}` : "—";
}

function MonitorTable({ rows }) {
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
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/** Every assigned student's progress and event counts, refreshed every 10 seconds while open. */
export default function LiveMonitorTab({ examId }) {
  const [state, setState] = useState({ rows: null, error: null, updatedAt: null });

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
        {state.updatedAt && ` · Last updated ${timeFormat.format(state.updatedAt)}`}
      </p>
      <ErrorAlert error={state.error} />
      <p className="alert alert-info">{REVIEW_NOTE}</p>
      {state.rows &&
        (state.rows.length === 0 ? (
          <EmptyState title="No students assigned" />
        ) : (
          <MonitorTable rows={state.rows} />
        ))}
    </>
  );
}
