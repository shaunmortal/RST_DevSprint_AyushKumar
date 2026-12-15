import { Link } from "react-router";

import { withQuery } from "../../api/client.js";
import { Badge, EmptyState } from "../../components/ui.jsx";
import { formatDateTime, formatPercent } from "../../utils/format.js";
import { DownloadButton } from "../admin/DownloadButton.jsx";
import { ATTEMPT_TONES, attemptStatusLabel } from "./labels.js";
import Stat from "./Stat.jsx";

function averagePercent(results) {
  if (results.length === 0) {
    return null;
  }
  return results.reduce((sum, result) => sum + Number(result.percentage), 0) / results.length;
}

/** Pass/fail summary tiles and a table of ResultDto rows; with `examId`, an "Export CSV" button. */
export default function ResultsView({ results, showExam = false, examId = null }) {
  if (results.length === 0) {
    return (
      <EmptyState title="No results yet">
        Results appear here as soon as students submit (or are auto-submitted at the deadline).
      </EmptyState>
    );
  }

  const passed = results.filter((result) => result.isPassed).length;
  return (
    <>
      <div className="stats">
        <Stat label="Submitted attempts" value={results.length} />
        <Stat label="Passed" value={passed} tone="success" />
        <Stat label="Failed" value={results.length - passed} tone="danger" />
        <Stat label="Average score" value={formatPercent(averagePercent(results))} />
      </div>
      {examId && (
        <div className="toolbar">
          <DownloadButton path={withQuery("/results/export", { examId })}>
            Export CSV
          </DownloadButton>
        </div>
      )}
      <div className="table-wrap">
        <table className="table">
          <thead>
            <tr>
              <th>Student</th>
              {showExam && <th>Exam</th>}
              <th>Status</th>
              <th>Submitted</th>
              <th className="num">Marks</th>
              <th className="num">Score</th>
              <th>Result</th>
              <th className="num">Correct</th>
              <th className="num">Wrong</th>
              <th className="num">Unanswered</th>
            </tr>
          </thead>
          <tbody>
            {results.map((result) => (
              <tr key={result.attemptId}>
                <td>
                  {result.studentName}
                  <div className="muted small">{result.studentEmail}</div>
                </td>
                {showExam && (
                  <td>
                    <Link to={`/exams/${result.examId}`}>{result.examTitle}</Link>
                  </td>
                )}
                <td>
                  <Badge tone={ATTEMPT_TONES[result.status]}>
                    {attemptStatusLabel(result.status)}
                  </Badge>
                </td>
                <td className="small">{formatDateTime(result.submittedAtUtc)}</td>
                <td className="num">
                  {result.obtainedMarks} / {result.totalMarks}
                </td>
                <td className="num">{formatPercent(result.percentage)}</td>
                <td>
                  <Badge tone={result.isPassed ? "success" : "danger"}>
                    {result.isPassed ? "Passed" : "Failed"}
                  </Badge>
                </td>
                <td className="num">{result.correctCount}</td>
                <td className="num">{result.wrongCount}</td>
                <td className="num">{result.unansweredCount}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}
