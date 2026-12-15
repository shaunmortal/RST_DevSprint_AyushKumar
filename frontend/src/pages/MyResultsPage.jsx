import { Badge, EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { formatDateTime, formatPercent } from "../utils/format.js";
import { FINISHED_ATTEMPT_BADGES } from "./exams/labels.js";

function AttemptBadge({ status }) {
  const [label, tone] = FINISHED_ATTEMPT_BADGES[status];
  return <Badge tone={tone}>{label}</Badge>;
}

function Summary({ results }) {
  const passed = results.filter((result) => result.isPassed).length;
  const average = results.reduce((sum, result) => sum + result.percentage, 0) / results.length;
  return (
    <div className="stats">
      <div className="stat">
        <div className="stat-value">{results.length}</div>
        <div className="stat-label">Published results</div>
      </div>
      <div className="stat">
        <div className="stat-value">{passed}</div>
        <div className="stat-label">Passed</div>
      </div>
      <div className="stat">
        <div className="stat-value">{results.length - passed}</div>
        <div className="stat-label">Failed</div>
      </div>
      <div className="stat">
        <div className="stat-value">{formatPercent(average)}</div>
        <div className="stat-label">Average percentage</div>
      </div>
    </div>
  );
}

export default function MyResultsPage() {
  const { data: results, error, loading } = useApi("/student/results");

  if (loading) {
    return <Loading />;
  }

  return (
    <>
      <PageHeader
        title="My results"
        subtitle="Results appear here after your examiner publishes them."
      />
      <ErrorAlert error={error} />
      {results?.length === 0 && (
        <EmptyState title="No published results yet">
          Check again after your examiner publishes the results of an exam you took.
        </EmptyState>
      )}
      {results?.length > 0 && (
        <>
          <Summary results={results} />
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">Exam</th>
                  <th scope="col">Submitted</th>
                  <th scope="col" className="num">
                    Marks
                  </th>
                  <th scope="col" className="num">
                    Percentage
                  </th>
                  <th scope="col">Result</th>
                  <th scope="col" className="num">
                    Correct
                  </th>
                  <th scope="col" className="num">
                    Wrong
                  </th>
                  <th scope="col" className="num">
                    Unanswered
                  </th>
                </tr>
              </thead>
              <tbody>
                {results.map((result) => (
                  <tr key={result.attemptId}>
                    <td>
                      <strong>{result.examTitle}</strong>
                      <div className="small muted">Pass mark {result.passingMarks}</div>
                    </td>
                    <td>
                      {formatDateTime(result.submittedAtUtc)}
                      <div>
                        <AttemptBadge status={result.status} />
                      </div>
                    </td>
                    <td className="num">
                      {result.obtainedMarks} / {result.totalMarks}
                    </td>
                    <td className="num">{formatPercent(result.percentage)}</td>
                    <td>
                      <Badge>{result.isPassed ? "Passed" : "Failed"}</Badge>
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
      )}
    </>
  );
}
