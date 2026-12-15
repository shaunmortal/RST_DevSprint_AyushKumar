import { useState } from "react";

import { Modal } from "../components/ui.jsx";
import { Field, FormModal } from "../pages/admin/forms.jsx";
import { hasErrors, useAction } from "../pages/admin/helpers.js";
import { useAuth } from "./authContext.js";
import { passwordChangeErrors } from "./passwordRules.js";

// [name, label, autocomplete token, hint]
const FIELDS = [
  ["currentPassword", "Current password", "current-password"],
  ["newPassword", "New password", "new-password", "8 to 128 characters."],
  ["repeatedPassword", "Repeat the new password", "new-password"],
];

/** The logged-in user changes their own password. */
export function ChangePasswordModal({ onClose }) {
  const { changePassword } = useAuth();
  const [values, setValues] = useState({
    currentPassword: "",
    newPassword: "",
    repeatedPassword: "",
  });
  const [errors, setErrors] = useState({});
  const [changed, setChanged] = useState(false);
  const { run, busy, error } = useAction();

  function handleSubmit() {
    const found = passwordChangeErrors(values);
    setErrors(found);
    if (hasErrors(found)) {
      return;
    }
    run(async () => {
      await changePassword(values.currentPassword, values.newPassword);
      setChanged(true);
    });
  }

  if (changed) {
    return (
      <Modal
        open
        title="Password changed"
        onClose={onClose}
        footer={
          <button type="button" className="btn btn-primary" onClick={onClose}>
            Done
          </button>
        }
      >
        <p>
          Use your new password the next time you log in. Every other browser or tab where you were
          logged in has been logged out.
        </p>
      </Modal>
    );
  }

  return (
    <FormModal
      formId="change-password-form"
      title="Change password"
      error={error}
      busy={busy}
      submitLabel="Change password"
      onSubmit={handleSubmit}
      onClose={onClose}
    >
      {FIELDS.map(([name, label, autoComplete, hint]) => (
        <Field key={name} id={`password-${name}`} label={label} error={errors[name]} hint={hint}>
          {(control) => (
            <input
              {...control}
              type="password"
              value={values[name]}
              onChange={(event) =>
                setValues((current) => ({ ...current, [name]: event.target.value }))
              }
              maxLength={128}
              autoComplete={autoComplete}
            />
          )}
        </Field>
      ))}
    </FormModal>
  );
}
