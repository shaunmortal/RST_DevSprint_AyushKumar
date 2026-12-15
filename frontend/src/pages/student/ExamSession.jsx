import { useRef, useState } from "react";

import { api } from "../../api/client.js";
import { ErrorAlert, Modal } from "../../components/ui.jsx";
import { isAnswered, useAnswerSync } from "../../hooks/useAnswerSync.js";
import { useCameraRecorder } from "../../hooks/useCameraRecorder.js";
import { useExamMonitor } from "../../hooks/useExamMonitor.js";
import { useFaceMonitor } from "../../hooks/useFaceMonitor.js";
import { usePaperLock } from "../../hooks/usePaperLock.js";
import { useServerCountdown } from "../../hooks/useServerCountdown.js";
import { useTamperGuard } from "../../hooks/useTamperGuard.js";
import { countLabel, formatCountdown } from "../../utils/format.js";
import { ConnectionBanner } from "./ConnectionBanner.jsx";
import {
  CameraPreview,
  FaceCheckStatus,
  PaperLock,
  TamperedPaper,
  Watermark,
} from "./Proctoring.jsx";
import { QuestionNavigator, QuestionView } from "./QuestionPanel.jsx";

const WARNING_REMAINING_MS = 5 * 60 * 1000;
const DANGER_REMAINING_MS = 60 * 1000;

const SAVE_STATUS_TEXT = {
  saved: "All answers saved",
  pending: "Saving...",
  saving: "Saving...",
  offline: "Offline – answers kept on this device, will retry",
  failed: "Could not save – answers kept on this device, will retry",
};

const NOT_SAVED_MESSAGE =
  "Some answers are not saved on the server yet. Check your connection and submit again.";

/** Answers that never reached the server do not count; say so instead of hiding it. */
function withUnsentAnswers(message, unsentCount) {
  return unsentCount > 0
    ? `${message} ${countLabel(unsentCount, "answer")} did not reach the server in time and could not be counted.`
    : message;
}

/** At the deadline the server finalizes the attempt itself, so the student never needs to act. */
function timeOverMessage(error) {
  return error.status === 409
    ? "Time is over. Your exam was submitted automatically."
    : "Time is over. The server submits your exam automatically at the deadline, but this device could not reach it to confirm.";
}

function timerTone(remainingMs) {
  if (remainingMs <= DANGER_REMAINING_MS) {
    return "danger";
  }
  return remainingMs <= WARNING_REMAINING_MS ? "warning" : "";
}

function MonitorWarning({ warning, onDismiss }) {
  const { counts } = warning;
  const blocked = counts.Copy + counts.Cut + counts.Paste + counts.ContextMenu;
  return (
    <div className="alert alert-warning monitor-warning" role="alert">
      <div>
        <strong>{warning.message}</strong>
        <div className="small">
          Recorded so far: {countLabel(counts.TabHidden, "tab switch", "tab switches")},{" "}
          {countLabel(counts.WindowBlur, "focus loss", "focus losses")},{" "}
          {countLabel(counts.FullscreenExit, "full-screen exit")},{" "}
          {countLabel(blocked, "copy/paste/right-click attempt")}. These are review signals for your
          examiner.
        </div>
      </div>
      <button type="button" className="btn btn-ghost btn-sm" onClick={onDismiss}>
        Dismiss
      </button>
    </div>
  );
}

function SubmitModal({
  open,
  answeredCount,
  total,
  unansweredPenalty,
  submitting,
  error,
  onCancel,
  onConfirm,
}) {
  const unanswered = total - answeredCount;
  const outcome =
    unansweredPenalty > 0
      ? `lose ${countLabel(unanswered * unansweredPenalty, "mark")}`
      : "get zero marks";
  // A submit that is still running cannot be hidden: no close button, and Esc is ignored.
  return (
    <Modal
      open={open}
      title="Submit your exam?"
      onClose={onCancel}
      blocking={submitting}
      footer={
        <>
          <button type="button" className="btn" onClick={onCancel} disabled={submitting}>
            Keep working
          </button>
          <button
            type="button"
            className="btn btn-primary"
            onClick={onConfirm}
            disabled={submitting}
          >
            {submitting ? "Submitting..." : "Submit exam"}
          </button>
        </>
      }
    >
      <p>
        You have answered <strong>{answeredCount}</strong> of <strong>{total}</strong> questions.
      </p>
      {unanswered > 0 && (
        <div className="alert alert-warning">
          {unanswered} {unanswered === 1 ? "question is" : "questions are"} not answered and will{" "}
          {outcome}.
        </div>
      )}
      <p className="muted">After you submit, you cannot change your answers.</p>
      <ErrorAlert error={error} />
    </Modal>
  );
}

/** The exam in progress: server timer, autosaved answers, navigation, monitoring and submit. */
export function ExamSession({ attempt, onFinished }) {
  const { attemptId, questions } = attempt;
  const [currentIndex, setCurrentIndex] = useState(0);
  const [warning, setWarning] = useState(null);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [confirmKey, setConfirmKey] = useState(0);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState(null);
  const [timeUp, setTimeUp] = useState(false);
  const submittingRef = useRef(false);
  const finishedRef = useRef(false);
  const timeUpRef = useRef(false);
  const checkingTimeRef = useRef(false);
  const rootRef = useRef(null);
  const [tamperReason, setTamperReason] = useState(null);

  const { remainingMs, syncClock, serverNow } = useServerCountdown(
    attempt.deadlineUtc,
    attempt.serverNowUtc,
    handleTimeUp,
  );
  const sync = useAnswerSync({
    attemptId,
    questions,
    onSaved: handleSaved,
    onClosed: handleClosed,
  });
  // Monitoring, the paper lock and the camera keep running while a submit is pending, so a submit
  // that fails leaves the student on a locked, monitored paper. Only answering pauses.
  const active = !timeUp;
  useExamMonitor({ attemptId, enabled: active, onWarning: setWarning });
  const paperLock = usePaperLock(active);
  const camera = useCameraRecorder({
    attemptId,
    enabled: active && attempt.requireCamera,
    serverNow,
  });
  const faceCheck = useFaceMonitor({
    attemptId,
    enabled: active && attempt.requireCamera,
    stream: camera.stream,
  });
  const cameraOff = attempt.requireCamera && camera.status !== "on";
  const paperLocked =
    active && (paperLock.awayReason !== null || paperLock.fullscreenMissing || cameraOff);
  useTamperGuard({
    rootRef,
    enabled: active && tamperReason === null,
    locked: paperLocked,
    onTamper: handleTamper,
  });

  const answeredCount = questions.filter((q) => isAnswered(sync.answers[q.questionId])).length;
  const question = questions[currentIndex];
  const locked = submitting || timeUp;

  function finish(outcome) {
    if (finishedRef.current) {
      return;
    }
    finishedRef.current = true;
    sync.discard();
    onFinished(outcome);
  }

  function handleSaved(response) {
    syncClock(response.serverNowUtc);
  }

  function handleClosed(error) {
    finish({ kind: "closed", message: withUnsentAnswers(error.message, sync.countPending()) });
  }

  function handleTamper(reason) {
    setTamperReason(reason);
    api(`/student/attempts/${attemptId}/activity`, {
      method: "POST",
      body: { eventType: "PaperTampered", details: reason, clientTime: new Date().toISOString() },
    }).catch(() => {}); // best effort: the reload below shows the original paper either way
  }

  // The lock can open over a submit dialog that is already open, and the dialog under it cannot
  // be used. A new dialog (new key) is always shown on top of the lock.
  function openSubmitAboveLock() {
    setConfirmKey((key) => key + 1);
    setConfirmOpen(true);
  }

  // The countdown estimates the server's clock from this device's clocks, so a device clock set
  // forward reaches zero early. Ask the server first: with time left the countdown carries on,
  // and only a real time-up ends the attempt.
  async function handleTimeUp() {
    if (timeUpRef.current || checkingTimeRef.current) {
      return;
    }
    checkingTimeRef.current = true;
    const timeLeft = await serverHasTimeLeft();
    checkingTimeRef.current = false;
    if (timeLeft || finishedRef.current) {
      return;
    }
    timeUpRef.current = true;
    setTimeUp(true);
    setConfirmOpen(false);
    submitExam();
  }

  /** Resumes the attempt (the start endpoint is idempotent) to read the server's clock. */
  async function serverHasTimeLeft() {
    try {
      const fresh = await api(`/student/exams/${attempt.examId}/attempt`, { method: "POST" });
      if (Date.parse(fresh.deadlineUtc) > Date.parse(fresh.serverNowUtc)) {
        syncClock(fresh.serverNowUtc);
        return true;
      }
    } catch {
      // Closed (409) or unreachable: the time is treated as over, as before.
    }
    return false;
  }

  // Also finishes a manual submit that was still running when the time ran out: after the
  // deadline the server has submitted the attempt, so the student must not be left waiting.
  async function submitExam() {
    if (submittingRef.current || finishedRef.current) {
      return;
    }
    submittingRef.current = true;
    setSubmitting(true);
    setSubmitError(null);
    await sync.flush(); // send the last answers first
    if (finishedRef.current) {
      return; // the server closed the attempt while the answers were being saved
    }
    if (!timeUpRef.current && sync.countPending() > 0) {
      submittingRef.current = false;
      setSubmitting(false);
      setSubmitError(NOT_SAVED_MESSAGE);
      return;
    }
    try {
      const response = await api(`/student/attempts/${attemptId}/submit`, { method: "POST" });
      finish({ kind: "submitted", response });
    } catch (error) {
      // 409: the server has already finalized the attempt (deadline passed or already submitted).
      if (error.status === 409 || timeUpRef.current) {
        const message = timeUpRef.current ? timeOverMessage(error) : error.message;
        finish({ kind: "closed", message: withUnsentAnswers(message, sync.countPending()) });
        return;
      }
      submittingRef.current = false;
      setSubmitting(false);
      setSubmitError(error);
    }
  }

  if (tamperReason !== null) {
    return (
      <div className="exam-page">
        <TamperedPaper reason={tamperReason} />
      </div>
    );
  }

  return (
    <div className="exam-page" ref={rootRef}>
      <p className="print-notice">Printing is disabled during the exam.</p>
      <header className="exam-header">
        <div className="exam-header-inner">
          <div className="exam-title">
            <h1>{attempt.title}</h1>
            <div className="small muted">
              Answered {answeredCount} of {questions.length} ·{" "}
              <output className={`save-status ${sync.status}`}>
                {SAVE_STATUS_TEXT[sync.status]}
              </output>
            </div>
          </div>
          {camera.stream && <CameraPreview stream={camera.stream} />}
          {camera.stream && faceCheck && <FaceCheckStatus status={faceCheck} />}
          <div className={`exam-timer ${timerTone(remainingMs)}`}>
            <span className="small">Time left</span>
            <strong>{formatCountdown(remainingMs / 1000)}</strong>
          </div>
          <button
            type="button"
            className="btn btn-primary"
            onClick={() => setConfirmOpen(true)}
            disabled={locked}
          >
            Submit exam
          </button>
        </div>
      </header>

      <ConnectionBanner
        saveStatus={sync.status}
        pendingCount={sync.pendingCount}
        deadlineUtc={attempt.deadlineUtc}
        remainingMs={remainingMs}
      />

      {(timeUp || warning) && (
        <div className="exam-alerts">
          {timeUp ? (
            <div className="alert alert-warning" role="alert">
              Time is over. Submitting your answers...
            </div>
          ) : (
            <MonitorWarning warning={warning} onDismiss={() => setWarning(null)} />
          )}
        </div>
      )}

      <main className="exam-body">
        <Watermark attemptId={attemptId} />
        <aside className="card exam-sidebar">
          <QuestionNavigator
            questions={questions}
            answers={sync.answers}
            currentIndex={currentIndex}
            onSelect={setCurrentIndex}
          />
          {attempt.instructions && (
            <details className="exam-instructions-box">
              <summary>Instructions</summary>
              <p>{attempt.instructions}</p>
            </details>
          )}
          <p className="small muted">
            Leaving the exam window blurs the paper until you return. Tab switches, focus loss,
            full-screen exits and copy/paste attempts are recorded for your examiner to review. If
            the internet drops, keep this tab open: your answers wait on this device and are sent
            when the connection returns.
          </p>
        </aside>
        <QuestionView
          question={question}
          index={currentIndex}
          total={questions.length}
          selectedOptionId={sync.answers[question.questionId] ?? null}
          disabled={locked}
          onAnswer={sync.selectAnswer}
          onPrevious={() => setCurrentIndex((index) => index - 1)}
          onNext={() => setCurrentIndex((index) => index + 1)}
        />
      </main>

      <SubmitModal
        key={confirmKey}
        open={confirmOpen}
        answeredCount={answeredCount}
        unansweredPenalty={attempt.unansweredPenalty}
        total={questions.length}
        submitting={submitting}
        error={submitError}
        onCancel={() => setConfirmOpen(false)}
        onConfirm={submitExam}
      />
      <PaperLock
        open={paperLocked}
        lock={paperLock}
        camera={attempt.requireCamera ? camera : null}
        remainingMs={remainingMs}
        onSubmit={openSubmitAboveLock}
      />
    </div>
  );
}
