import { useState } from "react";
import { useParams } from "react-router";

import { Badge, EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { formatDateTime } from "../utils/format.js";
import ActivityLogTable from "./exams/ActivityLogTable.jsx";
import ExamActions from "./exams/ExamActions.jsx";
import ExamOverviewTab from "./exams/ExamOverviewTab.jsx";
import { MAX_LOGS, REVIEW_NOTE } from "./exams/labels.js";
import LiveMonitorTab from "./exams/LiveMonitorTab.jsx";
import ResultsView from "./exams/ResultsView.jsx";
import Stat from "./exams/Stat.jsx";
import "./ExamDetailPage.css";

const TABS = [
  ["overview", "Overview"],
  ["results", "Results"],
  ["monitor", "Live monitor"],
  ["activity", "Activity log"],
];

function ResultsTab({ examId, resultsPublished }) {
  const { data, error, loading } = useApi(`/results?examId=${examId}`);
  if (loading) {
    return <Loading />;
  }
  return (
    <>
      <p className={`alert ${resultsPublished ? "alert-success" : "alert-info"}`}>
        {resultsPublished
          ? "Results are published: each student can see their own marks."
          : "Results are hidden from students until you publish them."}
      </p>
      <ErrorAlert error={error} />
      {data && <ResultsView results={data} examId={examId} />}
    </>
  );
}

function ActivityTab({ examId }) {
  const { data, error, loading } = useApi(`/monitoring/logs?examId=${examId}`);
  if (loading) {
    return <Loading />;
  }
  return (
    <>
      <p className="alert alert-info">{REVIEW_NOTE}</p>
      <ErrorAlert error={error} />
      {data?.length >= MAX_LOGS && (
        <p className="hint">
          Showing the latest {MAX_LOGS} events. Filter by student on the Activity logs page to see
          older ones.
        </p>
      )}
      {data?.length === 0 && <EmptyState title="No activity recorded for this exam" />}
      {data?.length > 0 && <ActivityLogTable logs={data} />}
    </>
  );
}

export default function ExamDetailPage() {
  const { examId } = useParams();
  const { data, error, loading, reload } = useApi(`/exams/${examId}`);
  const [tab, setTab] = useState("overview");
  const [actionError, setActionError] = useState(null);

  if (loading) {
    return <Loading />;
  }
  if (error) {
    return (
      <>
        <PageHeader title="Exam" />
        <ErrorAlert error={error} />
      </>
    );
  }

  const { exam } = data;
  return (
    <>
      <PageHeader
        title={exam.title}
        subtitle={`${exam.subjectName} · ${formatDateTime(exam.startAtUtc)} to ${formatDateTime(exam.endAtUtc)}`}
      >
        <ExamActions exam={exam} onChanged={reload} onError={setActionError} />
      </PageHeader>
      <div className="row exam-badges">
        <Badge>{exam.status}</Badge>
        <Badge>{exam.isPublished ? "Published" : "Draft"}</Badge>
        <Badge tone={exam.resultsPublished ? "success" : "muted"}>
          {exam.resultsPublished ? "Results published" : "Results hidden"}
        </Badge>
      </div>
      <ErrorAlert error={actionError} />

      <div className="stats">
        <Stat
          label="Duration"
          value={exam.durationMinutes ? `${exam.durationMinutes} min` : "Until end"}
        />
        <Stat label="Total marks" value={exam.totalMarks} />
        <Stat label="Passing marks" value={exam.passingMarks} />
        <Stat label="Questions" value={exam.questionCount} />
        <Stat label="Assigned students" value={exam.assignedCount} />
        <Stat label="Attempts" value={exam.attemptCount} />
      </div>

      <div className="tabs" role="tablist" aria-label="Exam sections">
        {TABS.map(([key, label]) => (
          <button
            key={key}
            type="button"
            role="tab"
            id={`exam-tab-${key}`}
            className="tab"
            aria-selected={tab === key}
            aria-controls={tab === key ? "exam-tab-panel" : undefined}
            onClick={() => setTab(key)}
          >
            {label}
          </button>
        ))}
      </div>
      <div role="tabpanel" id="exam-tab-panel" aria-labelledby={`exam-tab-${tab}`}>
        {tab === "overview" && <ExamOverviewTab detail={data} onChanged={reload} />}
        {tab === "results" && (
          <ResultsTab examId={exam.id} resultsPublished={exam.resultsPublished} />
        )}
        {tab === "monitor" && (
          <LiveMonitorTab examId={exam.id} requireCamera={exam.requireCamera} />
        )}
        {tab === "activity" && <ActivityTab examId={exam.id} />}
      </div>
    </>
  );
}
