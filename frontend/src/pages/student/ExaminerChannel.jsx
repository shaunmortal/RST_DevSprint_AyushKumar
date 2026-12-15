import { useState } from "react";

import { Modal } from "../../components/ui.jsx";
import { useExaminerChannel } from "../../hooks/useMonitorHub.js";

// The API words a refused request on an ended attempt the same way.
const ENDED_TEXT = "Your examiner ended this exam.";

/**
 * The examiner's live messages during the exam. A warning covers the paper until the student presses
 * OK; several are shown one after another. When the examiner ends the exam, onEnded(message) runs.
 */
export function ExaminerChannel({ attemptId, onEnded }) {
  const [warnings, setWarnings] = useState([]);
  useExaminerChannel(attemptId, {
    onWarning: (message) => setWarnings((queue) => [...queue, message]),
    onEnded: (reason) => onEnded(reason ? `${ENDED_TEXT} Reason: ${reason}` : ENDED_TEXT),
  });

  return (
    <Modal
      open={warnings.length > 0}
      title="Message from your examiner"
      blocking
      footer={
        <button
          type="button"
          className="btn btn-primary"
          onClick={() => setWarnings((queue) => queue.slice(1))}
        >
          OK
        </button>
      }
    >
      <p className="examiner-message">{warnings[0]}</p>
      <p className="small muted">This message is kept with your exam. The timer keeps running.</p>
    </Modal>
  );
}
