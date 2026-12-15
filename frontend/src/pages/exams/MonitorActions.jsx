import { useEffect, useId, useRef, useState } from "react";

import { api } from "../../api/client.js";
import { ErrorAlert, Modal } from "../../components/ui.jsx";
import { countLabel } from "../../utils/format.js";

// Same limit as the API (ExaminerActionRules.MaxTextLength).
const MAX_TEXT_LENGTH = 300;

const DIALOGS = {
  warn: {
    title: (name) => `Warn ${name}`,
    intro:
      "The message appears on the student's screen at once, over the paper, until they press OK. It is also kept in the activity log.",
    label: "Message",
    placeholder: "Please keep your eyes on your own screen.",
    path: (attemptId) => `/monitoring/attempts/${attemptId}/warnings`,
    field: "message",
    submit: "Send warning",
    sending: "Sending...",
    buttonClass: "btn-primary",
  },
  end: {
    title: (name) => `End ${name}'s exam?`,
    intro:
      "The exam is submitted now with the answers saved so far and marked automatically. The student cannot continue, and this cannot be undone.",
    label: "Reason (shown to the student)",
    placeholder: "A mobile phone was used during the exam.",
    path: (attemptId) => `/monitoring/attempts/${attemptId}/end`,
    field: "reason",
    submit: "End exam",
    sending: "Ending...",
    buttonClass: "btn-danger",
  },
};

/** Warn and End exam buttons for an attempt in progress, with the number of warnings already sent. */
export function AttemptActions({ row, onSelect }) {
  if (row.attemptStatus !== "InProgress") {
    return <span className="muted">—</span>;
  }
  const warnings = row.eventCounts.ExaminerWarning ?? 0;
  return (
    <>
      <div className="actions">
        <button
          type="button"
          className="btn btn-sm"
          aria-label={`Warn ${row.studentName}`}
          onClick={() => onSelect({ kind: "warn", row })}
        >
          Warn
        </button>
        <button
          type="button"
          className="btn btn-sm btn-danger"
          aria-label={`End exam for ${row.studentName}`}
          onClick={() => onSelect({ kind: "end", row })}
        >
          End exam
        </button>
      </div>
      {warnings > 0 && <div className="muted small">{countLabel(warnings, "warning")} sent</div>}
    </>
  );
}

/**
 * Sends a warning to the student, or ends their exam, with the required text. onDone() runs when the
 * action succeeded, or failed because the attempt changed meanwhile, so the monitor can re-read it.
 */
export function ExaminerActionDialog({ action, onClose, onDone }) {
  const { kind, row } = action;
  const dialog = DIALOGS[kind];
  const [text, setText] = useState("");
  const [sending, setSending] = useState(false);
  const [error, setError] = useState(null);
  const textRef = useRef(null);
  const formId = useId();
  const fieldId = useId();
  const hintId = useId();
  const empty = text.trim() === "";

  useEffect(() => {
    // The dialog focuses its close button first; the text is what the examiner wants to type.
    textRef.current.focus();
  }, []);

  async function handleSubmit(event) {
    event.preventDefault();
    if (empty || sending) {
      return;
    }
    setSending(true);
    setError(null);
    try {
      await api(dialog.path(row.attemptId), {
        method: "POST",
        body: { [dialog.field]: text.trim() },
      });
      onDone();
      onClose();
    } catch (failure) {
      setSending(false);
      setError(failure);
      // 404 / 409: the attempt finished or is gone; show its current state behind the dialog.
      if (failure.status === 404 || failure.status === 409) {
        onDone();
      }
    }
  }

  return (
    <Modal
      open
      title={dialog.title(row.studentName)}
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn" onClick={onClose}>
            Cancel
          </button>
          <button
            type="submit"
            form={formId}
            className={`btn ${dialog.buttonClass}`}
            disabled={empty || sending}
          >
            {sending ? dialog.sending : dialog.submit}
          </button>
        </>
      }
    >
      <form id={formId} className="stack" onSubmit={handleSubmit}>
        <p>{dialog.intro}</p>
        <div className="field">
          <label htmlFor={fieldId}>{dialog.label}</label>
          <textarea
            id={fieldId}
            ref={textRef}
            value={text}
            onChange={(event) => setText(event.target.value)}
            placeholder={dialog.placeholder}
            maxLength={MAX_TEXT_LENGTH}
            required
            disabled={sending}
            aria-describedby={hintId}
          />
          <span id={hintId} className="hint">
            {text.length} / {MAX_TEXT_LENGTH} characters
          </span>
        </div>
        <ErrorAlert error={error} />
      </form>
    </Modal>
  );
}
