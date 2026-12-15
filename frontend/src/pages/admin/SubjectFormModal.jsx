import { useState } from "react";

import { api } from "../../api/client.js";
import { Field, FormModal } from "./forms.jsx";
import { hasErrors, lengthError, useAction } from "./helpers.js";

// Mirrors SubjectRequest in backend/Dtos/QuestionBankDtos.cs.
function validate(values) {
  return {
    name: lengthError("Name", values.name, 2, 100),
    description: lengthError("Description", values.description, 0, 500),
  };
}

/** Creates a subject (`subject` = null) or edits one. */
export function SubjectFormModal({ subject, onClose, onSaved }) {
  const [values, setValues] = useState({
    name: subject?.name ?? "",
    description: subject?.description ?? "",
  });
  const [errors, setErrors] = useState({});
  const { run, busy, error } = useAction();

  const update = (field) => (event) =>
    setValues((current) => ({ ...current, [field]: event.target.value }));

  function handleSubmit() {
    const found = validate(values);
    setErrors(found);
    if (hasErrors(found)) {
      return;
    }

    const body = { name: values.name.trim(), description: values.description.trim() || null };
    run(async () => {
      if (subject) {
        await api(`/subjects/${subject.id}`, { method: "PUT", body });
      } else {
        await api("/subjects", { method: "POST", body });
      }
      onSaved();
    });
  }

  return (
    <FormModal
      formId="subject-form"
      title={subject ? `Edit ${subject.name}` : "New subject"}
      error={error}
      busy={busy}
      submitLabel={subject ? "Save changes" : "Create subject"}
      onSubmit={handleSubmit}
      onClose={onClose}
    >
      <Field id="subject-name" label="Name" error={errors.name}>
        {(control) => (
          <input {...control} value={values.name} onChange={update("name")} maxLength={100} />
        )}
      </Field>
      <Field
        id="subject-description"
        label="Description (optional)"
        error={errors.description}
        hint="Up to 500 characters."
      >
        {(control) => (
          <textarea
            {...control}
            value={values.description}
            onChange={update("description")}
            maxLength={500}
          />
        )}
      </Field>
    </FormModal>
  );
}
