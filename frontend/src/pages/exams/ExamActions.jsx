import { useState } from "react";
import { Link, useNavigate } from "react-router";

import { api } from "../../api/client.js";
import { Modal } from "../../components/ui.jsx";

/**
 * Edit, publish, results and delete buttons for one exam (ExamSummaryDto).
 * Editing, unpublishing and deleting are only offered before any student has started;
 * the API enforces the same rules. Errors are reported through onError.
 */
export default function ExamActions({ exam, onChanged, onError }) {
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false);
  const [confirmingDelete, setConfirmingDelete] = useState(false);
  const notStarted = exam.attemptCount === 0;

  async function run(path, method, body, afterSuccess) {
    setBusy(true);
    onError(null);
    try {
      await api(path, { method, body });
      afterSuccess();
    } catch (actionError) {
      onError(actionError);
    } finally {
      setBusy(false);
    }
  }

  function togglePublished() {
    run(`/exams/${exam.id}/publish`, "PATCH", { isPublished: !exam.isPublished }, onChanged);
  }

  function toggleResults() {
    run(
      `/exams/${exam.id}/results-publish`,
      "PATCH",
      { isPublished: !exam.resultsPublished },
      onChanged,
    );
  }

  function deleteExam() {
    setConfirmingDelete(false);
    run(`/exams/${exam.id}`, "DELETE", undefined, () => navigate("/exams"));
  }

  return (
    <>
      {notStarted && (
        <Link to={`/exams/${exam.id}/edit`} className="btn">
          Edit
        </Link>
      )}
      {(notStarted || !exam.isPublished) && (
        <button type="button" className="btn" disabled={busy} onClick={togglePublished}>
          {exam.isPublished ? "Unpublish" : "Publish"}
        </button>
      )}
      <button type="button" className="btn" disabled={busy} onClick={toggleResults}>
        {exam.resultsPublished ? "Hide results" : "Publish results"}
      </button>
      {notStarted && (
        <button
          type="button"
          className="btn btn-danger"
          disabled={busy}
          onClick={() => setConfirmingDelete(true)}
        >
          Delete
        </button>
      )}

      <Modal
        open={confirmingDelete}
        title="Delete exam?"
        onClose={() => setConfirmingDelete(false)}
        footer={
          <>
            <button type="button" className="btn" onClick={() => setConfirmingDelete(false)}>
              Cancel
            </button>
            <button type="button" className="btn btn-danger" onClick={deleteExam}>
              Delete exam
            </button>
          </>
        }
      >
        <p>
          &ldquo;{exam.title}&rdquo; will be deleted with its question list and student assignments.
          This cannot be undone.
        </p>
      </Modal>
    </>
  );
}
