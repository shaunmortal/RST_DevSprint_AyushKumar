import { useState } from "react";

import { api } from "../api/client.js";
import { useAuth } from "../auth/authContext.js";
import { EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { SubjectFormModal } from "./admin/SubjectFormModal.jsx";
import { ConfirmModal } from "./admin/forms.jsx";

export default function SubjectsPage() {
  const { user } = useAuth();
  const isAdmin = user.role === "Admin";
  const { data: subjects, error, loading, reload } = useApi("/subjects");
  // null = closed, { mode: "form", subject } = create (subject null) or edit, { mode: "delete", subject }
  const [dialog, setDialog] = useState(null);

  const close = () => setDialog(null);
  function handleSaved() {
    setDialog(null);
    reload();
  }

  return (
    <>
      <PageHeader title="Subjects" subtitle="Questions and exams are grouped by subject.">
        <button
          type="button"
          className="btn btn-primary"
          onClick={() => setDialog({ mode: "form", subject: null })}
        >
          New subject
        </button>
      </PageHeader>

      <ErrorAlert error={error} />
      {loading && <Loading />}
      {subjects && subjects.length === 0 && (
        <EmptyState title="No subjects yet">Create a subject to start adding questions.</EmptyState>
      )}
      {subjects && subjects.length > 0 && (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Description</th>
                <th scope="col" className="num">
                  Questions
                </th>
                <th scope="col">Actions</th>
              </tr>
            </thead>
            <tbody>
              {subjects.map((subject) => (
                <tr key={subject.id}>
                  <td>{subject.name}</td>
                  <td className="muted">{subject.description || "—"}</td>
                  <td className="num">{subject.questionCount}</td>
                  <td>
                    <div className="actions">
                      <button
                        type="button"
                        className="btn btn-sm"
                        onClick={() => setDialog({ mode: "form", subject })}
                      >
                        Edit
                      </button>
                      {isAdmin && (
                        <button
                          type="button"
                          className="btn btn-sm btn-danger"
                          onClick={() => setDialog({ mode: "delete", subject })}
                        >
                          Delete
                        </button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {dialog?.mode === "form" && (
        <SubjectFormModal subject={dialog.subject} onClose={close} onSaved={handleSaved} />
      )}
      {dialog?.mode === "delete" && (
        <ConfirmModal
          title="Delete subject"
          onClose={close}
          onConfirm={async () => {
            await api(`/subjects/${dialog.subject.id}`, { method: "DELETE" });
            handleSaved();
          }}
        >
          <p>
            Delete <strong>{dialog.subject.name}</strong>? A subject that still has questions or
            exams cannot be deleted.
          </p>
        </ConfirmModal>
      )}
    </>
  );
}
