import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router";

import { Badge, EmptyState, ErrorAlert, Loading, Modal, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { enterFullscreen } from "../hooks/useExamMonitor.js";
import { formatDateTime } from "../utils/format.js";
import "./student/student.css";

// Exams open at their start time on the server without anyone doing anything;
// refreshing the list regularly makes the "Start exam" button appear on time.
const REFRESH_INTERVAL_MS = 30_000;

const FINISHED_ATTEMPTS = {
  Submitted: ["Submitted", "success"],
  AutoSubmitted: ["Auto-submitted", "warning"],
};

function ExamAction({ exam, onStart }) {
  if (exam.attemptStatus === "InProgress") {
    return (
      <>
        <Badge tone="info">In progress</Badge>
        <Link
          to={`/my-exams/${exam.examId}/take`}
          className="btn btn-primary"
          onClick={enterFullscreen}
        >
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
      <button type="button" className="btn btn-primary" onClick={onStart}>
        Start exam
      </button>
    );
  }
  if (exam.status === "Upcoming") {
    return <span className="muted">Starts {formatDateTime(exam.startAtUtc)}</span>;
  }
  return <Badge tone="danger">Missed</Badge>;
}

function ExamCard({ exam, onStart }) {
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
            {exam.durationMinutes ? `${exam.durationMinutes} minutes` : "Until the exam ends"}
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
        <ExamAction exam={exam} onStart={onStart} />
      </div>
    </article>
  );
}

function StartModal({ exam, onCancel, onConfirm }) {
  return (
    <Modal
      open={Boolean(exam)}
      title={exam ? `Start "${exam.title}"?` : "Start exam"}
      onClose={onCancel}
      footer={
        <>
          <button type="button" className="btn" onClick={onCancel}>
            Cancel
          </button>
          <button type="button" className="btn btn-primary" onClick={onConfirm}>
            Start exam
          </button>
        </>
      }
    >
      {exam && (
        <div className="stack">
          <p>
            {exam.durationMinutes
              ? `You will have ${exam.durationMinutes} minutes, but the exam closes at ${formatDateTime(exam.endAtUtc)} at the latest.`
              : `You can work until the exam closes at ${formatDateTime(exam.endAtUtc)}.`}
          </p>
          <ul className="rules">
            <li>
              The timer runs on the server. When time is up, your exam is submitted automatically,
              even if you close the browser.
            </li>
            <li>Your answers are saved automatically as you go. You can submit only once.</li>
            <li>The exam opens in full screen. Please stay in full screen until you submit.</li>
            <li>
              If you leave the exam window or full screen, the paper is blurred until you choose to
              return. The timer keeps running.
            </li>
            <li>
              Tab switches, leaving the window, leaving full screen, and copy, paste or right-click
              attempts are recorded for your examiner to review. They do not change your marks.
            </li>
          </ul>
        </div>
      )}
    </Modal>
  );
}

export default function MyExamsPage() {
  const { data: exams, error, loading, refreshing, reload } = useApi("/student/exams");
  const [examToStart, setExamToStart] = useState(null);
  const navigate = useNavigate();

  useEffect(() => {
    const timer = setInterval(reload, REFRESH_INTERVAL_MS);
    return () => clearInterval(timer);
  }, [reload]);

  function startExam() {
    enterFullscreen(); // must happen inside the click; the exam screen keeps the same page
    navigate(`/my-exams/${examToStart.examId}/take`);
  }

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
          <ExamCard key={exam.examId} exam={exam} onStart={() => setExamToStart(exam)} />
        ))}
      </div>
      <StartModal exam={examToStart} onCancel={() => setExamToStart(null)} onConfirm={startExam} />
    </>
  );
}
