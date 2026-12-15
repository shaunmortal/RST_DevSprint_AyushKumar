import { useState } from "react";

import { api } from "../../api/client.js";
import { Field, FormModal } from "./forms.jsx";
import { emailError, hasErrors, lengthError, useAction } from "./helpers.js";

const ROLES = ["Admin", "Examiner", "Student"];

// Mirrors CreateUserRequest / UpdateUserRequest in backend/Dtos/UserDtos.cs.
function validate(values, isNew) {
  const errors = {
    fullName: lengthError("Full name", values.fullName, 2, 120),
    email: emailError(values.email),
    role: ROLES.includes(values.role) ? undefined : "Choose a role.",
  };
  // Passwords are not trimmed: spaces can be part of a password.
  const { password } = values;
  if ((isNew || password) && (password.length < 8 || password.length > 128)) {
    errors.password = "Password must be 8 to 128 characters.";
  }
  return errors;
}

/** Creates a user (`user` = null) or edits one; when editing, the password is optional. */
export function UserFormModal({ user, onClose, onSaved }) {
  const isNew = !user;
  const [values, setValues] = useState({
    fullName: user?.fullName ?? "",
    email: user?.email ?? "",
    role: user?.role ?? "Student",
    password: "",
  });
  const [errors, setErrors] = useState({});
  const { run, busy, error } = useAction();

  const update = (field) => (event) =>
    setValues((current) => ({ ...current, [field]: event.target.value }));

  function handleSubmit() {
    const found = validate(values, isNew);
    setErrors(found);
    if (hasErrors(found)) {
      return;
    }

    const body = {
      fullName: values.fullName.trim(),
      email: values.email.trim(),
      role: values.role,
    };
    run(async () => {
      if (isNew) {
        await api("/users", { method: "POST", body: { ...body, password: values.password } });
      } else {
        await api(`/users/${user.id}`, {
          method: "PUT",
          body: { ...body, newPassword: values.password || null },
        });
      }
      onSaved();
    });
  }

  return (
    <FormModal
      formId="user-form"
      title={isNew ? "New user" : `Edit ${user.fullName}`}
      error={error}
      busy={busy}
      submitLabel={isNew ? "Create user" : "Save changes"}
      onSubmit={handleSubmit}
      onClose={onClose}
    >
      <Field id="user-full-name" label="Full name" error={errors.fullName}>
        {(control) => (
          <input
            {...control}
            value={values.fullName}
            onChange={update("fullName")}
            maxLength={120}
            autoComplete="off"
          />
        )}
      </Field>
      <Field id="user-email" label="Email" error={errors.email}>
        {(control) => (
          <input
            {...control}
            type="email"
            value={values.email}
            onChange={update("email")}
            maxLength={256}
            autoComplete="off"
          />
        )}
      </Field>
      <Field id="user-role" label="Role" error={errors.role}>
        {(control) => (
          <select {...control} value={values.role} onChange={update("role")}>
            {ROLES.map((role) => (
              <option key={role} value={role}>
                {role}
              </option>
            ))}
          </select>
        )}
      </Field>
      <Field
        id="user-password"
        label={isNew ? "Password" : "New password (optional)"}
        error={errors.password}
        hint={isNew ? "8 to 128 characters." : "Leave empty to keep the current password."}
      >
        {(control) => (
          <input
            {...control}
            type="password"
            value={values.password}
            onChange={update("password")}
            maxLength={128}
            autoComplete="new-password"
          />
        )}
      </Field>
    </FormModal>
  );
}
