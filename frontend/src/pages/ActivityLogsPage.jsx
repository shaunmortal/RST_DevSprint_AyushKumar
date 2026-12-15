import { useSearchParams } from "react-router";

import { EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { DownloadButton } from "./admin/DownloadButton.jsx";
import { withQuery } from "./admin/helpers.js";
import ActivityLogTable from "./exams/ActivityLogTable.jsx";
import {
  CAMERA_CHECK_TYPES,
  countByType,
  EVENT_GROUPS,
  EVENT_LABELS,
  groupTotal,
  REVIEW_NOTE,
} from "./exams/labels.js";
import Stat from "./exams/Stat.jsx";

// The API returns at most this many events per request (newest first).
const MAX_LOGS = 1000;

function logsPath(examId, studentId) {
  const query = new URLSearchParams();
  if (examId) {
    query.set("examId", examId);
  }
  if (studentId) {
    query.set("studentId", studentId);
  }
  const text = query.toString();
  return text ? `/monitoring/logs?${text}` : "/monitoring/logs";
}

/** Students that appear in the logs, sorted by name, for the student filter. */
function distinctStudents(logs) {
  const byId = new Map(logs.map((log) => [log.studentId, log]));
  return [...byId.values()]
    .map((log) => ({ id: log.studentId, name: log.studentName, email: log.studentEmail }))
    .toSorted((a, b) => a.name.localeCompare(b.name));
}

/** Browser activity of the exams the user can see. ?examId= and ?studentId= filter the list. */
export default function ActivityLogsPage() {
  const [params, setParams] = useSearchParams();
  const examId = params.get("examId") ?? "";
  const studentId = params.get("studentId") ?? "";
  const exams = useApi("/exams");
  // Logs filtered by exam only: they also provide the students for the student filter.
  const examLogs = useApi(logsPath(examId, ""));
  const studentLogs = useApi(studentId ? logsPath(examId, studentId) : null);
  const logs = studentId ? studentLogs : examLogs;

  function changeExam(value) {
    // A student from another exam may have no events here, so the student filter starts over.
    setParams(value ? { examId: value } : {});
  }

  function changeStudent(value) {
    setParams({ ...(examId && { examId }), ...(value && { studentId: value }) });
  }

  const counts = countByType(logs.data ?? []);
  return (
    <>
      <PageHeader
        title="Activity logs"
        subtitle="Browser, camera, voice and AI review events recorded while students took exams."
      >
        {logs.data?.length > 0 && (
          <DownloadButton path={withQuery("/monitoring/logs/export", { examId, studentId })}>
            Export CSV
          </DownloadButton>
        )}
      </PageHeader>
      <p className="alert alert-info">{REVIEW_NOTE}</p>
      <div className="toolbar">
        <div className="field">
          <label htmlFor="activity-exam">Exam</label>
          <select
            id="activity-exam"
            value={examId}
            disabled={exams.loading}
            onChange={(event) => changeExam(event.target.value)}
          >
            <option value="">All exams</option>
            {(exams.data ?? []).map((exam) => (
              <option key={exam.id} value={exam.id}>
                {exam.title}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="activity-student">Student</label>
          <select
            id="activity-student"
            value={studentId}
            disabled={!examLogs.data}
            onChange={(event) => changeStudent(event.target.value)}
          >
            <option value="">All students</option>
            {distinctStudents(examLogs.data ?? []).map((student) => (
              <option key={student.id} value={student.id}>
                {student.name} ({student.email})
              </option>
            ))}
          </select>
        </div>
      </div>
      <ErrorAlert error={exams.error ?? logs.error} />

      {logs.loading && <Loading />}
      {logs.data && (
        <>
          <div className="stats">
            <Stat label="Events" value={logs.data.length} />
            {EVENT_GROUPS.map((group) => (
              <Stat key={group.key} label={group.label} value={groupTotal(counts, group)} />
            ))}
            {CAMERA_CHECK_TYPES.map((type) => (
              <Stat key={type} label={EVENT_LABELS[type]} value={counts[type] ?? 0} />
            ))}
          </div>
          {logs.data.length >= MAX_LOGS && (
            <p className="hint">
              Showing the latest {MAX_LOGS} events. Filter by exam or student to see older ones.
            </p>
          )}
          {logs.data.length === 0 ? (
            <EmptyState title="No activity recorded">
              Events appear here when students switch tabs, leave full screen or copy and paste, and
              when the camera, microphone or AI review flags something during an exam.
            </EmptyState>
          ) : (
            <ActivityLogTable logs={logs.data} showExam />
          )}
        </>
      )}
    </>
  );
}
