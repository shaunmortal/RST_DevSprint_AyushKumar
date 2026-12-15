import { useSearchParams } from "react-router";

import { ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import ResultsView from "./exams/ResultsView.jsx";

/** Results of the exams the user can see (examiners: own exams, admins: all). ?examId= filters. */
export default function ResultsPage() {
  const [params, setParams] = useSearchParams();
  const examId = params.get("examId") ?? "";
  const exams = useApi("/exams");
  const results = useApi(examId ? `/results?examId=${examId}` : "/results");

  return (
    <>
      <PageHeader
        title="Results"
        subtitle="Marks of submitted attempts. Students see their own results only after they are published."
      />
      <div className="toolbar">
        <div className="field">
          <label htmlFor="results-exam">Exam</label>
          <select
            id="results-exam"
            value={examId}
            disabled={exams.loading}
            onChange={(event) =>
              setParams(event.target.value ? { examId: event.target.value } : {})
            }
          >
            <option value="">All exams</option>
            {(exams.data ?? []).map((exam) => (
              <option key={exam.id} value={exam.id}>
                {exam.title}
              </option>
            ))}
          </select>
        </div>
      </div>
      <ErrorAlert error={exams.error ?? results.error} />
      {results.loading ? (
        <Loading />
      ) : (
        results.data && (
          <ResultsView results={results.data} showExam={!examId} examId={examId || null} />
        )
      )}
    </>
  );
}
