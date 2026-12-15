import { useEffect, useState } from "react";
import { useParams } from "react-router";

import { api } from "../api/client.js";
import { Loading } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { enterFullscreen } from "../hooks/useExamMonitor.js";
import { useMediaCheck } from "../hooks/useMediaCheck.js";
import { CompletionView, ExamShell, StartError } from "./student/ExamMessages.jsx";
import { ExamSession } from "./student/ExamSession.jsx";
import { PreExamCheck } from "./student/PreExamCheck.jsx";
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

/** Uploads the three identity photos. 409 means they are already stored, e.g. from another tab. */
async function uploadPhotos(attemptId, photos) {
  const form = new FormData();
  for (const [pose, photo] of Object.entries(photos)) {
    form.append(pose.toLowerCase(), photo.blob, `${pose.toLowerCase()}.jpg`);
  }
  try {
    await api(`/student/attempts/${attemptId}/identity-photos`, { method: "POST", body: form });
  } catch (error) {
    if (error.status !== 409) {
      throw error;
    }
  }
}

const isCameraResume = (exam) => exam?.attemptStatus === "InProgress" && exam.requireCamera;

/** A resumed camera attempt tells whether its identity photos are stored; null while loading. */
function useResumedAttempt(examId, exam) {
  const [resumed, setResumed] = useState({ attempt: null, error: null });

  useEffect(() => {
    if (!isCameraResume(exam)) {
      return undefined;
    }
    let active = true;
    startOrResume(examId).then(
      (attempt) => active && setResumed({ attempt, error: null }),
      (error) => active && setResumed({ attempt: null, error }),
    );
    return () => {
      active = false;
    };
  }, [examId, exam]); // `exam` is a new object after a reload, so "Try again" resumes again

  return isCameraResume(exam) ? resumed : { attempt: null, error: null };
}

const CLOSED = { status: 409, message: "This exam is not open for you." };

/**
 * Full-page exam screen (no navigation bar): the pre-exam check, then the paper. Starting is
 * idempotent on the server, so a refresh or a lost connection resumes the same attempt with its
 * saved answers and deadline. The camera stream of the check is recorded during the exam.
 */
export default function TakeExamPage() {
  const { examId } = useParams();
  const exams = useApi("/student/exams");
  const exam = exams.data?.find((item) => String(item.examId) === examId) ?? null;
  const [outcome, setOutcome] = useState(null);
  const [entry, setEntry] = useState({ attempt: null, baseline: null });
  const [entering, setEntering] = useState(false);
  const [enterError, setEnterError] = useState(null);
  const media = useMediaCheck(Boolean(exam?.requireCamera) && outcome === null);
  const resumed = useResumedAttempt(examId, exam);

  async function enter({ photos, baseline }) {
    enterFullscreen(); // must happen inside the click; the paper opens on this same page
    setEntering(true);
    setEnterError(null);
    try {
      const attempt = await startOrResume(examId);
      if (attempt.requireCamera && !attempt.identityPhotosTaken) {
        await uploadPhotos(attempt.attemptId, photos);
      }
      setEntry({ attempt, baseline });
    } catch (error) {
      setEnterError(error);
      setEntering(false);
    }
  }

  function finish(result) {
    media.release(); // the camera light goes off once the exam is over
    setOutcome(result);
  }

  if (outcome) {
    return <CompletionView outcome={outcome} />;
  }
  if (entry.attempt) {
    return (
      <ExamSession
        attempt={entry.attempt}
        initialStream={media.stream}
        baseline={entry.baseline}
        onFinished={finish}
      />
    );
  }
  if (exams.error || resumed.error) {
    return <StartError error={exams.error ?? resumed.error} onRetry={exams.reload} />;
  }
  if (exams.loading || (isCameraResume(exam) && !resumed.attempt)) {
    return (
      <ExamShell>
        <Loading label="Opening your exam..." />
      </ExamShell>
    );
  }
  const open =
    exam?.attemptStatus === "InProgress" || (exam?.status === "Active" && !exam.attemptStatus);
  if (!open) {
    return <StartError error={exam ? CLOSED : { status: 404 }} onRetry={exams.reload} />;
  }
  return (
    <PreExamCheck
      exam={exam}
      media={media}
      photosNeeded={!resumed.attempt?.identityPhotosTaken}
      entering={entering}
      error={enterError}
      onEnter={enter}
    />
  );
}
