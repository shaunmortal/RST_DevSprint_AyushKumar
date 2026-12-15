import { useEffect, useId, useRef } from "react";

// Small shared building blocks used by every page.

export function PageHeader({ title, subtitle, children }) {
  return (
    <div className="page-header">
      <div>
        <h1>{title}</h1>
        {subtitle && <p className="muted">{subtitle}</p>}
      </div>
      {children && <div className="actions">{children}</div>}
    </div>
  );
}

export function Loading({ label = "Loading..." }) {
  return (
    <output className="loading">
      <span className="spinner" aria-hidden="true" />
      {label}
    </output>
  );
}

/** Shows an ApiError (or any Error / string). Renders nothing when there is no error. */
export function ErrorAlert({ error }) {
  if (!error) {
    return null;
  }
  return (
    <div className="alert alert-error" role="alert">
      {typeof error === "string" ? error : error.message}
    </div>
  );
}

export function EmptyState({ title, children }) {
  return (
    <div className="empty">
      <strong>{title}</strong>
      {children && <div className="muted">{children}</div>}
    </div>
  );
}

/** Previous / Next below a long list. Renders nothing when all rows fit on one page. */
export function Pagination({ page, pages, onChange, label }) {
  if (pages === 1) {
    return null;
  }
  return (
    <nav className="pagination" aria-label={label}>
      <button
        type="button"
        className="btn btn-sm"
        aria-label="Previous page"
        disabled={page === 1}
        onClick={() => onChange(page - 1)}
      >
        Previous
      </button>
      <span aria-live="polite">
        Page {page} of {pages}
      </span>
      <button
        type="button"
        className="btn btn-sm"
        aria-label="Next page"
        disabled={page === pages}
        onClick={() => onChange(page + 1)}
      >
        Next
      </button>
    </nav>
  );
}

const BADGE_TONES = {
  Active: "success",
  InProgress: "info",
  Submitted: "success",
  AutoSubmitted: "warning",
  Upcoming: "info",
  Completed: "muted",
  Published: "success",
  Draft: "muted",
  Passed: "success",
  Failed: "danger",
  Admin: "danger",
  Examiner: "info",
  Student: "muted",
};

/** Coloured label; the tone is picked from the text unless given. */
export function Badge({ children, tone }) {
  return (
    <span className={`badge badge-${tone ?? BADGE_TONES[children] ?? "muted"}`}>{children}</span>
  );
}

/** Accessible modal built on the native <dialog> element (focus handling and Esc for free). */
/**
 * A modal <dialog>. A `blocking` modal has no close button and cannot be dismissed with Esc: if the
 * browser closes it anyway, it is shown again while `open` is still true.
 */
export function Modal({
  open,
  title,
  onClose,
  children,
  footer,
  className = "",
  blocking = false,
}) {
  const dialogRef = useRef(null);
  const titleId = useId();

  useEffect(() => {
    const dialog = dialogRef.current;
    if (open && !dialog.open) {
      dialog.showModal();
    } else if (!open && dialog.open) {
      dialog.close();
    }
  }, [open]);

  function handleClose() {
    if (blocking && open) {
      dialogRef.current.showModal();
      return;
    }
    onClose?.();
  }

  return (
    <dialog
      ref={dialogRef}
      className={`modal ${className}`.trim()}
      onClose={handleClose}
      onCancel={blocking ? (event) => event.preventDefault() : undefined}
      aria-labelledby={titleId}
    >
      <div className="modal-header">
        <h2 id={titleId}>{title}</h2>
        {!blocking && (
          <button
            type="button"
            className="btn btn-ghost btn-sm"
            onClick={onClose}
            aria-label="Close"
          >
            ✕
          </button>
        )}
      </div>
      <div className="modal-body">{children}</div>
      {footer && <div className="modal-footer">{footer}</div>}
    </dialog>
  );
}
