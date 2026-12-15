import { useState } from "react";

import { api } from "../../api/client.js";
import { ErrorAlert, Loading } from "../../components/ui.jsx";
import { useApi } from "../../hooks/useApi.js";
import StudentChecklist from "../exams/StudentChecklist.jsx";
import { Field, FormModal } from "./forms.jsx";
import { lengthError, useAction } from "./helpers.js";

/** Creates a student group (`group` = null) or edits one. */
export function StudentGroupFormModal({ group, onClose, onSaved }) {
  const [name, setName] = useState(group?.name ?? "");
  const [nameError, setNameError] = useState(undefined);
  const [studentIds, setStudentIds] = useState(group?.studentIds ?? []);
  const students = useApi("/exams/assignable-students");
  const { run, busy, error } = useAction();

  function handleSubmit() {
    // Mirrors StudentGroupRequest in backend/Dtos/StudentGroupDtos.cs.
    const found = lengthError("Name", name, 2, 80);
    setNameError(found);
    if (found) {
      return;
    }

    const body = { name: name.trim(), studentIds };
    run(async () => {
      if (group) {
        await api(`/student-groups/${group.id}`, { method: "PUT", body });
      } else {
        await api("/student-groups", { method: "POST", body });
      }
      onSaved();
    });
  }

  return (
    <FormModal
      formId="student-group-form"
      title={group ? `Edit ${group.name}` : "New student group"}
      error={error}
      busy={busy}
      submitLabel={group ? "Save changes" : "Create group"}
      onSubmit={handleSubmit}
      onClose={onClose}
    >
      <Field id="student-group-name" label="Name" error={nameError}>
        {(control) => (
          <input
            {...control}
            value={name}
            onChange={(event) => setName(event.target.value)}
            maxLength={80}
          />
        )}
      </Field>
      <fieldset>
        <legend className="field-label">Students ({studentIds.length} selected)</legend>
        {students.loading && <Loading />}
        <ErrorAlert error={students.error} />
        {students.data && (
          <StudentChecklist
            students={students.data}
            selectedIds={studentIds}
            onChange={setStudentIds}
          />
        )}
      </fieldset>
    </FormModal>
  );
}
