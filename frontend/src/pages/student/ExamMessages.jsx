import { Link } from "react-router";

import { Badge } from "../../components/ui.jsx";
import { formatDateTime, formatPercent } from "../../utils/format.js";

// Full-page screens shown around the exam: why it could not open, and what happened after it ended.

export function ExamShell({ children }) {
  return (
    <div className="exam-page">
      <header className="exam-header">
        <div className="exam-header-inner">
          <span className="brand">
            <span className="brand-mark" aria-hidden="true">
              ES
            </span>
            ExamSphere
          </span>
          <span className="spacer" />
          <Link to="/my-exams" className="btn btn-ghost btn-sm">
            Back to my exams
          </Link>
        </div>
      </header>
      <main className="container exam-message">{children}</main>
    </div>
  );
}

/** The exam could not be opened (not started yet, ended, already submitted, offline...). */
export function StartError({ error, onRetry }) {
  const finished = error.status === 409; // already submitted, or time over and auto-submitted
  const message =
    error.status === 404 ? "This exam was not found, or it is not assigned to you." : error.message;

  return (
    <ExamShell>
      <div className="card stack">
        <h1>{finished ? "This exam is closed" : "The exam could not be opened"}</h1>
        <div className={`alert ${finished ? "alert-info" : "alert-warning"}`} role="alert">
          {message}
        </div>
        <div className="actions">
          {finished ? (
            <Link to="/my-results" className="btn btn-primary">
              My results
            </Link>
          ) : (
            <button type="button" className="btn btn-primary" onClick={onRetry}>
              Try again
            </button>
          )}
          <Link to="/my-exams" className="btn">
            Back to my exams
          </Link>
        </div>
      </div>
    </ExamShell>
  );
}

function ResultSummary({ result }) {
  return (
    <div className="stats">
      <div className="stat">
        <div className="stat-value">
          {result.obtainedMarks} / {result.totalMarks}
        </div>
        <div className="stat-label">Marks (pass mark {result.passingMarks})</div>
      </div>
      <div className="stat">
        <div className="stat-value">{formatPercent(result.percentage)}</div>
        <div className="stat-label">Percentage</div>
      </div>
      <div className="stat">
        <div className="stat-value">
          <Badge>{result.isPassed ? "Passed" : "Failed"}</Badge>
        </div>
        <div className="stat-label">Result</div>
      </div>
      <div className="stat">
        <div className="stat-value">
          {result.correctCount} / {result.wrongCount} / {result.unansweredCount}
        </div>
        <div className="stat-label">Correct / wrong / unanswered</div>
      </div>
    </div>
  );
}

function outcomeMessage(outcome) {
  if (outcome.kind === "closed") {
    return outcome.message;
  }
  const { status, submittedAtUtc } = outcome.response;
  return status === "AutoSubmitted"
    ? `Time was over, so your exam was submitted automatically at ${formatDateTime(submittedAtUtc)}.`
    : `Your answers were submitted at ${formatDateTime(submittedAtUtc)}.`;
}

/** Shown after a manual submit, an automatic submit at the deadline, or when the server closed the attempt. */
export function CompletionView({ outcome }) {
  const result = outcome.kind === "submitted" ? outcome.response.result : null;

  return (
    <ExamShell>
      <div className="card completion">
        <h1>{outcome.kind === "submitted" ? "Exam submitted" : "Exam closed"}</h1>
        <p>{outcomeMessage(outcome)}</p>
        {result ? (
          <ResultSummary result={result} />
        ) : (
          <div className="alert alert-info">
            Submitted. Results will appear when the examiner publishes them.
          </div>
        )}
        <div className="actions">
          <Link to="/my-exams" className="btn btn-primary">
            Back to my exams
          </Link>
          <Link to="/my-results" className="btn">
            My results
          </Link>
        </div>
      </div>
    </ExamShell>
  );
}
