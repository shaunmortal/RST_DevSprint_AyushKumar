import { Link } from "react-router";

import { useAuth } from "../auth/authContext.js";
import { Badge, EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { formatDateTime } from "../utils/format.js";
import { TIME_ZONE } from "../utils/timeZone.js";

function ExamTable({ exams, showCreator }) {
  return (
    <div className="table-wrap">
      <table className="table">
        <thead>
          <tr>
            <th>Exam</th>
            <th>Status</th>
            <th>Schedule</th>
            <th className="num">Duration</th>
            <th className="num">Pass / total</th>
            <th className="num">Questions</th>
            <th className="num">Students</th>
            <th className="num">Attempts</th>
            {showCreator && <th>Created by</th>}
          </tr>
        </thead>
        <tbody>
          {exams.map((exam) => (
            <tr key={exam.id}>
              <td>
                <Link to={`/exams/${exam.id}`}>
                  <strong>{exam.title}</strong>
                </Link>
                <div className="muted small">{exam.subjectName}</div>
              </td>
              <td>
                <div className="row">
                  <Badge>{exam.status}</Badge>
                  <Badge>{exam.isPublished ? "Published" : "Draft"}</Badge>
                  {exam.resultsPublished && <Badge tone="info">Results out</Badge>}
                </div>
              </td>
              <td className="small">
                {formatDateTime(exam.startAtUtc)}
                <div className="muted">to {formatDateTime(exam.endAtUtc)}</div>
              </td>
              <td className="num">
                {exam.durationMinutes ? `${exam.durationMinutes} min` : "Until end"}
              </td>
              <td className="num">
                {exam.passingMarks} / {exam.totalMarks}
              </td>
              <td className="num">{exam.questionCount}</td>
              <td className="num">{exam.assignedCount}</td>
              <td className="num">{exam.attemptCount}</td>
              {showCreator && <td>{exam.createdByName}</td>}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export default function ExamsPage() {
  const { user } = useAuth();
  const isExaminer = user.role === "Examiner";
  const { data: exams, error, loading } = useApi("/exams");
  const scope = isExaminer ? "Exams you have created." : "All exams in the system.";

  if (loading) {
    return <Loading />;
  }
  return (
    <>
      <PageHeader title="Exams" subtitle={`${scope} Times in ${TIME_ZONE}.`}>
        <Link to="/exams/new" className="btn btn-primary">
          Create exam
        </Link>
      </PageHeader>
      <ErrorAlert error={error} />
      {exams?.length === 0 && (
        <EmptyState title="No exams yet">
          {isExaminer
            ? "Create an exam, pick questions from your question bank and assign students."
            : "Create an exam for an examiner from their question bank, or wait for examiners to create theirs."}
        </EmptyState>
      )}
      {exams?.length > 0 && <ExamTable exams={exams} showCreator={!isExaminer} />}
    </>
  );
}
