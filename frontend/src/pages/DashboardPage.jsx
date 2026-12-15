import { Link } from "react-router";

import { useAuth } from "../auth/authContext.js";
import { Badge, EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { formatPercent } from "../utils/format.js";
import "./DashboardPage.css";

// Each tile adds up the counts of the listed event types.
const ACTIVITY_TILES = [
  ["Tab switches", ["TabHidden"]],
  ["Focus lost", ["WindowBlur"]],
  ["Fullscreen exits", ["FullscreenExit"]],
  ["Copy / cut / paste", ["Copy", "Cut", "Paste"]],
  ["Right-click menu", ["ContextMenu"]],
];

function Stat({ label, value }) {
  return (
    <div className="stat">
      <div className="stat-value">{value}</div>
      <div className="stat-label">{label}</div>
    </div>
  );
}

function resultTotals(exams) {
  const totals = { submitted: 0, passed: 0, failed: 0 };
  for (const exam of exams) {
    totals.submitted += exam.submittedCount;
    totals.passed += exam.passedCount;
    totals.failed += exam.failedCount;
  }
  const evaluated = totals.passed + totals.failed;
  return { ...totals, passRate: evaluated === 0 ? null : (totals.passed * 100) / evaluated };
}

function ExamTable({ exams, canCreate }) {
  if (exams.length === 0) {
    return (
      <EmptyState title="No exams yet">
        {canCreate ? (
          <Link to="/exams/new">Create your first exam</Link>
        ) : (
          "Exams will appear here."
        )}
      </EmptyState>
    );
  }
  return (
    <div className="table-wrap">
      <table className="table">
        <thead>
          <tr>
            <th scope="col">Exam</th>
            <th scope="col">Status</th>
            <th scope="col" className="num">
              Assigned
            </th>
            <th scope="col" className="num">
              Started
            </th>
            <th scope="col" className="num">
              Submitted
            </th>
            <th scope="col" className="num">
              Passed
            </th>
            <th scope="col" className="num">
              Failed
            </th>
            <th scope="col" className="num">
              Average
            </th>
          </tr>
        </thead>
        <tbody>
          {exams.map((exam) => (
            <tr key={exam.examId}>
              <td>
                <Link to={`/exams/${exam.examId}`}>{exam.title}</Link>
              </td>
              <td>
                <Badge>{exam.status}</Badge>
              </td>
              <td className="num">{exam.assignedCount}</td>
              <td className="num">{exam.startedCount}</td>
              <td className="num">{exam.submittedCount}</td>
              <td className="num">{exam.passedCount}</td>
              <td className="num">{exam.failedCount}</td>
              <td className="num">{formatPercent(exam.averagePercentage)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function DashboardContent({ dashboard, isExaminer }) {
  // totalExaminers is only sent to admins.
  const showExaminers = typeof dashboard.totalExaminers === "number";
  const totals = resultTotals(dashboard.exams);

  return (
    <>
      <section className="dashboard-section" aria-labelledby="overview-heading">
        <h2 id="overview-heading">Overview</h2>
        <div className="stats">
          {showExaminers && <Stat label="Examiners" value={dashboard.totalExaminers} />}
          <Stat
            label={showExaminers ? "Students" : "Students in your exams"}
            value={dashboard.totalStudents}
          />
          <Stat label="Exams" value={dashboard.totalExams} />
          <Stat label="Upcoming" value={dashboard.upcomingExams} />
          <Stat label="Active now" value={dashboard.activeExams} />
          <Stat label="Completed" value={dashboard.completedExams} />
        </div>
      </section>

      <section className="dashboard-section" aria-labelledby="results-heading">
        <h2 id="results-heading">Results</h2>
        <div className="stats">
          <Stat label="Submitted attempts" value={totals.submitted} />
          <Stat label="Passed" value={totals.passed} />
          <Stat label="Failed" value={totals.failed} />
          <Stat label="Pass rate" value={formatPercent(totals.passRate)} />
        </div>
      </section>

      <section className="dashboard-section" aria-labelledby="activity-heading">
        <h2 id="activity-heading">Browser activity</h2>
        <p className="muted small">
          Best-effort review signals recorded during exams. They do not prove or prevent cheating
          and never change marks.
        </p>
        <div className="stats">
          {ACTIVITY_TILES.map(([label, types]) => (
            <Stat
              key={label}
              label={label}
              value={types.reduce((sum, type) => sum + (dashboard.eventCounts[type] ?? 0), 0)}
            />
          ))}
        </div>
      </section>

      <section className="dashboard-section" aria-labelledby="exams-heading">
        <h2 id="exams-heading">Participation and results by exam</h2>
        <ExamTable exams={dashboard.exams} canCreate={isExaminer} />
      </section>
    </>
  );
}

export default function DashboardPage() {
  const { user } = useAuth();
  const { data, error, loading, refreshing, reload } = useApi("/dashboard");
  const isExaminer = user.role === "Examiner";

  return (
    <>
      <PageHeader
        title="Dashboard"
        subtitle={
          isExaminer ? "Overview of your exams and students" : "Overview of the whole system"
        }
      >
        <button type="button" className="btn" onClick={reload} disabled={loading || refreshing}>
          {refreshing ? "Refreshing..." : "Refresh"}
        </button>
      </PageHeader>
      <ErrorAlert error={error} />
      {loading ? (
        <Loading />
      ) : (
        data && <DashboardContent dashboard={data} isExaminer={isExaminer} />
      )}
    </>
  );
}
