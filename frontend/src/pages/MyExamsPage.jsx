import { useEffect } from "react";
import { Link } from "react-router";

import { Badge, EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { countLabel, formatDateTime } from "../utils/format.js";
import "./student/student.css";

// Exams open at their start time on the server without anyone doing anything;
// refreshing the list regularly makes the "Start exam" button appear on time.
const REFRESH_INTERVAL_MS = 30_000;

const FINISHED_ATTEMPTS = {
  Submitted: ["Submitted", "success"],
  AutoSubmitted: ["Auto-submitted", "warning"],
};

// Start and Resume both open the pre-exam screen: details, instructions, declaration and, for
// camera exams, the system check with the identity photos.
function ExamAction({ exam }) {
  const takePath = `/my-exams/${exam.examId}/take`;
  if (exam.attemptStatus === "InProgress") {
    return (
      <>
        <Badge tone="info">In progress</Badge>
        <Link to={takePath} className="btn btn-primary">
          Resume exam
        </Link>
      </>
    );
  }
  const finished = FINISHED_ATTEMPTS[exam.attemptStatus];
  if (finished) {
    const [label, tone] = finished;
    return (
      <>
        <Badge tone={tone}>{label}</Badge>
        {exam.resultsPublished ? (
          <Link to="/my-results" className="btn">
            View result
          </Link>
        ) : (
          <span className="small muted">Result not published yet</span>
        )}
      </>
    );
  }
  if (exam.status === "Active") {
    return (
      <Link to={takePath} className="btn btn-primary">
        Start exam
      </Link>
    );
  }
  if (exam.status === "Upcoming") {
    return <span className="muted">Starts {formatDateTime(exam.startAtUtc)}</span>;
  }
  return <Badge tone="danger">Missed</Badge>;
}

function ExamCard({ exam }) {
  return (
    <article className="card exam-card">
      <div className="card-header">
        <div>
          <h2>{exam.title}</h2>
          <span className="small muted">{exam.subjectName}</span>
        </div>
        <Badge>{exam.status}</Badge>
      </div>
      {exam.description && <p className="exam-description">{exam.description}</p>}
      <dl className="exam-facts">
        <div>
          <dt>Starts</dt>
          <dd>{formatDateTime(exam.startAtUtc)}</dd>
        </div>
        <div>
          <dt>Ends</dt>
          <dd>{formatDateTime(exam.endAtUtc)}</dd>
        </div>
        <div>
          <dt>Duration</dt>
          <dd>
            {exam.durationMinutes
              ? countLabel(exam.durationMinutes, "minute")
              : "Until the exam ends"}
          </dd>
        </div>
        <div>
          <dt>Marks</dt>
          <dd>
            {exam.totalMarks} (pass mark {exam.passingMarks})
          </dd>
        </div>
        <div>
          <dt>Questions</dt>
          <dd>{exam.questionCount}</dd>
        </div>
      </dl>
      <div className="actions">
        <ExamAction exam={exam} />
      </div>
    </article>
  );
}

export default function MyExamsPage() {
  const { data: exams, error, loading, refreshing, reload } = useApi("/student/exams");

  useEffect(() => {
    const timer = setInterval(reload, REFRESH_INTERVAL_MS);
    return () => clearInterval(timer);
  }, [reload]);

  if (loading) {
    return <Loading />;
  }

  return (
    <>
      <PageHeader
        title="My exams"
        subtitle="Exams assigned to you. Times are shown in your local time zone."
      >
        <button type="button" className="btn" onClick={reload} disabled={refreshing}>
          {refreshing ? "Refreshing..." : "Refresh"}
        </button>
      </PageHeader>
      <ErrorAlert error={error} />
      {exams?.length === 0 && (
        <EmptyState title="No exams assigned yet">
          Exams appear here when your examiner assigns and publishes them.
        </EmptyState>
      )}
      <div className="grid-2">
        {exams?.map((exam) => (
          <ExamCard key={exam.examId} exam={exam} />
        ))}
      </div>
    </>
  );
}
