import { useState } from "react";

import { api } from "../../api/client.js";
import { ErrorAlert, Loading, Modal } from "../../components/ui.jsx";
import { useApi } from "../../hooks/useApi.js";
import AddStudentGroup from "./AddStudentGroup.jsx";
import StudentChecklist from "./StudentChecklist.jsx";
import { withAssignedStudents } from "./studentSelection.js";

/** Assigned students of one exam, with a "Manage students" dialog. */
export default function AssignedStudents({ detail, onChanged }) {
  const [open, setOpen] = useState(false);
  const [selection, setSelection] = useState([]);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(null);
  const students = useApi(open ? "/exams/assignable-students" : null);
  const listed = withAssignedStudents(students.data ?? [], detail.students);

  function openDialog() {
    setSelection(detail.students.map((student) => student.id));
    setError(null);
    setOpen(true);
  }

  async function save() {
    // Only active students can be added; students already assigned stay even if deactivated since.
    const listedIds = new Set(listed.map((student) => student.id));
    setSaving(true);
    setError(null);
    try {
      await api(`/exams/${detail.exam.id}/students`, {
        method: "PUT",
        body: { studentIds: selection.filter((id) => listedIds.has(id)) },
      });
      setOpen(false);
      onChanged();
    } catch (saveError) {
      setError(saveError);
    } finally {
      setSaving(false);
    }
  }

  function renderPicker() {
    if (students.loading) {
      return <Loading />;
    }
    if (students.error) {
      return <ErrorAlert error={students.error} />;
    }
    return (
      <div className="form">
        <AddStudentGroup selectedIds={selection} onChange={setSelection} />
        <StudentChecklist students={listed} selectedIds={selection} onChange={setSelection} />
      </div>
    );
  }

  return (
    <section className="card">
      <div className="card-header">
        <h2>Assigned students ({detail.students.length})</h2>
        <button type="button" className="btn btn-sm" onClick={openDialog}>
          Manage students
        </button>
      </div>
      {detail.students.length === 0 ? (
        <p className="muted">
          No students assigned yet. Students see the exam once it is published.
        </p>
      ) : (
        <ul className="plain-list">
          {detail.students.map((student) => (
            <li key={student.id}>
              {student.fullName} <span className="muted small">{student.email}</span>
            </li>
          ))}
        </ul>
      )}

      <Modal
        open={open}
        title="Manage students"
        onClose={() => setOpen(false)}
        footer={
          <>
            <button type="button" className="btn" onClick={() => setOpen(false)}>
              Cancel
            </button>
            <button
              type="button"
              className="btn btn-primary"
              disabled={saving || !students.data}
              onClick={save}
            >
              {saving ? "Saving..." : "Save"}
            </button>
          </>
        }
      >
        <ErrorAlert error={error} />
        <p className="hint">
          {selection.length} selected. Students who have already started this exam cannot be
          removed.
        </p>
        {open && renderPicker()}
      </Modal>
    </section>
  );
}
