import { useState } from "react";

import { api } from "../api/client.js";
import { EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { StudentGroupFormModal } from "./admin/StudentGroupFormModal.jsx";
import { ConfirmModal } from "./admin/forms.jsx";

export default function StudentGroupsPage() {
  const { data: groups, error, loading, reload } = useApi("/student-groups");
  // null = closed, { mode: "form", group } = create (group null) or edit, { mode: "delete", group }
  const [dialog, setDialog] = useState(null);

  const close = () => setDialog(null);
  function handleSaved() {
    setDialog(null);
    reload();
  }

  return (
    <>
      <PageHeader
        title="Student groups"
        subtitle="Add a whole class to an exam in one step. Changing a group later does not change the exam."
      >
        <button
          type="button"
          className="btn btn-primary"
          onClick={() => setDialog({ mode: "form", group: null })}
        >
          New group
        </button>
      </PageHeader>

      <ErrorAlert error={error} />
      {loading && <Loading />}
      {groups && groups.length === 0 && (
        <EmptyState title="No student groups yet">
          Create a group to assign its students to exams together.
        </EmptyState>
      )}
      {groups && groups.length > 0 && (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col" className="num">
                  Active students
                </th>
                <th scope="col">Actions</th>
              </tr>
            </thead>
            <tbody>
              {groups.map((group) => (
                <tr key={group.id}>
                  <td>{group.name}</td>
                  <td className="num">{group.studentIds.length}</td>
                  <td>
                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => setDialog({ mode: "form", group })}
                    >
                      Edit
                    </button>{" "}
                    <button
                      type="button"
                      className="btn btn-sm btn-danger"
                      onClick={() => setDialog({ mode: "delete", group })}
                    >
                      Delete
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {dialog?.mode === "form" && (
        <StudentGroupFormModal group={dialog.group} onClose={close} onSaved={handleSaved} />
      )}
      {dialog?.mode === "delete" && (
        <ConfirmModal
          title="Delete student group"
          onClose={close}
          onConfirm={async () => {
            await api(`/student-groups/${dialog.group.id}`, { method: "DELETE" });
            handleSaved();
          }}
        >
          <p>
            Delete <strong>{dialog.group.name}</strong>? Its students keep their accounts and their
            exams.
          </p>
        </ConfirmModal>
      )}
    </>
  );
}
