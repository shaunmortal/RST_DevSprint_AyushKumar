import { ErrorAlert, Modal } from "../../components/ui.jsx";
import { useAction } from "./helpers.js";

/**
 * Label, control and messages wired together for screen readers.
 * `children` is a function that receives the props for the control (id, aria-invalid, aria-describedby).
 */
export function Field({ id, label, error, hint, children }) {
  const hintId = hint ? `${id}-hint` : null;
  const errorId = error ? `${id}-error` : null;
  const describedBy = [hintId, errorId].filter(Boolean).join(" ") || undefined;

  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {children({ id, "aria-invalid": Boolean(error), "aria-describedby": describedBy })}
      {hint && (
        <span id={hintId} className="hint">
          {hint}
        </span>
      )}
      {error && (
        <span id={errorId} className="field-error">
          {error}
        </span>
      )}
    </div>
  );
}

/**
 * A modal holding one form, with Cancel and submit buttons in the footer.
 * Mount it only while it should be open: closing unmounts it, which also resets the form.
 */
export function FormModal({
  formId,
  title,
  error,
  busy,
  submitLabel = "Save",
  onSubmit,
  onClose,
  children,
}) {
  function handleSubmit(event) {
    event.preventDefault();
    onSubmit();
  }

  return (
    <Modal
      open
      title={title}
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" form={formId} className="btn btn-primary" disabled={busy}>
            {busy ? "Saving..." : submitLabel}
          </button>
        </>
      }
    >
      <ErrorAlert error={error} />
      <form id={formId} className="form" onSubmit={handleSubmit} noValidate>
        {children}
      </form>
    </Modal>
  );
}

/** Asks before a destructive action. `onConfirm` is async; an ApiError it throws is shown here. */
export function ConfirmModal({ title, confirmLabel = "Delete", onConfirm, onClose, children }) {
  const { run, busy, error } = useAction();

  return (
    <Modal
      open
      title={title}
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn" onClick={onClose}>
            Cancel
          </button>
          <button
            type="button"
            className="btn btn-danger"
            disabled={busy}
            onClick={() => run(onConfirm)}
          >
            {busy ? "Working..." : confirmLabel}
          </button>
        </>
      }
    >
      <ErrorAlert error={error} />
      {children}
    </Modal>
  );
}
