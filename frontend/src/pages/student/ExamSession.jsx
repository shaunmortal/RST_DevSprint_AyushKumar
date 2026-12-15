import { useRef, useState } from "react";

import { api } from "../../api/client.js";
import { ErrorAlert, Modal } from "../../components/ui.jsx";
import { useAiSnapshots } from "../../hooks/useAiSnapshots.js";
import { isAnswered, useAnswerSync } from "../../hooks/useAnswerSync.js";
import { useCameraRecorder } from "../../hooks/useCameraRecorder.js";
import { useExamMonitor } from "../../hooks/useExamMonitor.js";
import { useFaceMonitor } from "../../hooks/useFaceMonitor.js";
import { usePaperLock } from "../../hooks/usePaperLock.js";
import { useReviewMarks } from "../../hooks/useReviewMarks.js";
import { useServerCountdown } from "../../hooks/useServerCountdown.js";
import { useTamperGuard } from "../../hooks/useTamperGuard.js";
import { useVoiceMonitor, VOICE_NOTICE } from "../../hooks/useVoiceMonitor.js";
import { useVisitedQuestions } from "../../hooks/useVisitedQuestions.js";
import { countLabel } from "../../utils/format.js";
import { ConnectionBanner } from "./ConnectionBanner.jsx";
import { ExaminerChannel } from "./ExaminerChannel.jsx";
import { ExamTopBar } from "./ExamTopBar.jsx";
import { PaperLock, TamperedPaper, Watermark } from "./Proctoring.jsx";
import { QuestionView } from "./QuestionPanel.jsx";
import { ExamSummaryTable, QuestionPalette } from "./QuestionPalette.jsx";
import { questionState } from "./questionStatus.js";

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
  states,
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
      <ExamSummaryTable states={states} />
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

/**
 * The exam in progress: server timer, autosaved answers, navigation, monitoring and submit.
 * `initialStream` is the camera and microphone of the pre-exam check, `baseline` the room's noise
 * level measured there.
 */
export function ExamSession({ attempt, initialStream, baseline, onFinished }) {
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
    initialStream,
  });
  const faceCheck = useFaceMonitor({
    attemptId,
    enabled: active && attempt.requireCamera,
    stream: camera.stream,
  });
  const voice = useVoiceMonitor({
    attemptId,
    enabled: active && attempt.requireCamera,
    stream: camera.stream,
    baseline,
  });
  const aiReview = useAiSnapshots({
    attemptId,
    stream: camera.stream,
    intervalSeconds: attempt.aiSnapshotIntervalSeconds,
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

  const marks = useReviewMarks({ attemptId, questions, onClosed: handleClosed });
  const { visited, visit } = useVisitedQuestions(attemptId, questions[0].questionId);

  const answeredCount = questions.filter((q) => isAnswered(sync.answers[q.questionId])).length;
  const states = questions.map((q) =>
    questionState({
      answered: isAnswered(sync.answers[q.questionId]),
      marked: marks.marked.has(q.questionId),
      visited: visited.has(q.questionId),
    }),
  );
  const question = questions[currentIndex];
  const locked = submitting || timeUp;

  function goTo(index) {
    setCurrentIndex(index);
    visit(questions[index].questionId);
  }

  // Clear Response stays enabled, so keyboard focus is not lost when the answer goes.
  function clearResponse() {
    if (isAnswered(sync.answers[question.questionId])) {
      sync.selectAnswer(question.questionId, null);
    }
  }

  /** Save & Next and Mark for Review & Next: set this question's mark, then show the next one. */
  function setMarkAndNext(marked) {
    if (marks.marked.has(question.questionId) !== marked) {
      marks.setMark(question.questionId, marked);
    }
    sync.flush(); // answers are autosaved; this only sends the latest one without waiting
    goTo(Math.min(currentIndex + 1, questions.length - 1));
  }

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

  function handleEndedByExaminer(message) {
    finish({ kind: "closed", message: withUnsentAnswers(message, sync.countPending()) });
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
    <div className="exam-page cbt-screen" ref={rootRef}>
      <p className="print-notice">Printing is disabled during the exam.</p>
      <ExamTopBar title={attempt.title} saveStatus={sync.status} remainingMs={remainingMs} />

      <ConnectionBanner
        saveStatus={sync.status}
        pendingCount={sync.pendingCount}
        deadlineUtc={attempt.deadlineUtc}
        remainingMs={remainingMs}
      />

      {(timeUp || warning || voice.notice) && (
        <div className="exam-alerts">
          {timeUp && (
            <div className="alert alert-warning" role="alert">
              Time is over. Submitting your answers...
            </div>
          )}
          {!timeUp && warning && (
            <MonitorWarning warning={warning} onDismiss={() => setWarning(null)} />
          )}
          {!timeUp && voice.notice && (
            <div className="alert alert-warning monitor-warning" role="alert">
              <strong>{VOICE_NOTICE}</strong>
              <button type="button" className="btn btn-ghost btn-sm" onClick={voice.dismiss}>
                Dismiss
              </button>
            </div>
          )}
        </div>
      )}

      <main className="exam-body">
        <Watermark attemptId={attemptId} />
        <QuestionView
          question={question}
          number={currentIndex + 1}
          wrongAnswerPenalty={attempt.wrongAnswerPenalty}
          unansweredPenalty={attempt.unansweredPenalty}
          selectedOptionId={sync.answers[question.questionId] ?? null}
          disabled={locked}
          onAnswer={sync.selectAnswer}
          onClear={clearResponse}
          onPrevious={() => goTo(currentIndex - 1)}
          onMarkAndNext={() => setMarkAndNext(true)}
          onSaveAndNext={() => setMarkAndNext(false)}
        />
        <QuestionPalette
          questions={questions}
          states={states}
          currentIndex={currentIndex}
          onSelect={goTo}
          cameraStream={camera.stream}
          faceCheck={faceCheck}
          voice={attempt.requireCamera ? voice : null}
          aiReviewSeconds={aiReview ? attempt.aiSnapshotIntervalSeconds : null}
          instructions={attempt.instructions}
          submitDisabled={locked}
          onSubmit={() => setConfirmOpen(true)}
        />
      </main>

      <SubmitModal
        key={confirmKey}
        open={confirmOpen}
        states={states}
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
      <ExaminerChannel attemptId={attemptId} onEnded={handleEndedByExaminer} />
    </div>
  );
}
