import { TIME_ZONE } from "../../utils/timeZone.js";
import { EVENT_LABELS } from "./labels.js";

// Activity needs seconds, so this uses its own format instead of formatDateTime.
const timeFormat = new Intl.DateTimeFormat(undefined, {
  dateStyle: "medium",
  timeStyle: "medium",
  timeZone: TIME_ZONE,
});

function formatTime(utc) {
  return utc ? timeFormat.format(new Date(utc)) : "—";
}

/** Activity events as returned by GET /monitoring/logs (newest first). */
export default function ActivityLogTable({ logs, showExam = false }) {
  return (
    <div className="table-wrap">
      <table className="table">
        <thead>
          <tr>
            <th>Recorded (server time)</th>
            <th>Student</th>
            {showExam && <th>Exam</th>}
            <th>Event</th>
            <th>Details</th>
            <th>Warning shown</th>
            <th className="num">Duration</th>
          </tr>
        </thead>
        <tbody>
          {logs.map((log) => (
            <tr key={log.id}>
              <td
                className="small"
                title={
                  log.clientTimeUtc ? `Device time: ${formatTime(log.clientTimeUtc)}` : undefined
                }
              >
                {formatTime(log.recordedAtUtc)}
              </td>
              <td>
                {log.studentName}
                <div className="muted small">{log.studentEmail}</div>
              </td>
              {showExam && <td>{log.examTitle}</td>}
              <td>{EVENT_LABELS[log.eventType] ?? log.eventType}</td>
              <td className="small">
                {log.details ?? (log.examinerName ? `By ${log.examinerName}` : "—")}
              </td>
              <td className="small">{log.warningShown ?? "—"}</td>
              <td className="num">
                {log.durationSeconds === null ? "—" : `${log.durationSeconds} s`}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
