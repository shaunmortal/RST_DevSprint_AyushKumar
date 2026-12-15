import { useEffect, useState } from "react";
import { useParams } from "react-router";

import { api } from "../api/client.js";
import { Loading } from "../components/ui.jsx";
import { CompletionView, ExamShell, StartError } from "./student/ExamMessages.jsx";
import { ExamSession } from "./student/ExamSession.jsx";
import "./student/student.css";

// React StrictMode runs effects twice in development. Sharing one request per exam stops the
// second run from racing the first one and trying to start the same attempt twice.
const startRequests = new Map();

function startOrResume(examId) {
  if (!startRequests.has(examId)) {
    const request = api(`/student/exams/${examId}/attempt`, { method: "POST" });
    const forget = () => startRequests.delete(examId);
    request.then(forget, forget);
    startRequests.set(examId, request);
  }
  return startRequests.get(examId);
}

/**
 * Full-page exam screen (no navigation bar). Starting is idempotent on the server, so a refresh
 * or a lost connection simply resumes the same attempt with its saved answers and deadline.
 */
export default function TakeExamPage() {
  const { examId } = useParams();
  const [retries, setRetries] = useState(0);
  const [start, setStart] = useState({ key: null, attempt: null, error: null });
  const [outcome, setOutcome] = useState(null);
  const requestKey = `${examId}#${retries}`;

  useEffect(() => {
    let active = true;
    startOrResume(examId).then(
      (attempt) => {
        if (active) {
          setStart({ key: requestKey, attempt, error: null });
        }
      },
      (error) => {
        if (active) {
          setStart({ key: requestKey, attempt: null, error });
        }
      },
    );
    return () => {
      active = false;
    };
  }, [examId, requestKey]);

  if (outcome) {
    return <CompletionView outcome={outcome} />;
  }
  if (start.key !== requestKey) {
    return (
      <ExamShell>
        <Loading label="Opening your exam..." />
      </ExamShell>
    );
  }
  if (start.error) {
    return <StartError error={start.error} onRetry={() => setRetries((count) => count + 1)} />;
  }
  return <ExamSession attempt={start.attempt} onFinished={setOutcome} />;
}
