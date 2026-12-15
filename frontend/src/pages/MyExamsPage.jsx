import { useEffect, useRef, useState } from "react";
import { Link, useNavigate } from "react-router";

import { Badge, EmptyState, ErrorAlert, Loading, Modal, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { CAMERA_HELP, requestCameraPermission } from "../hooks/useCameraRecorder.js";
import {
  enterFullscreen,
  FULLSCREEN_SUPPORTED,
  FULLSCREEN_UNSUPPORTED,
} from "../hooks/useExamMonitor.js";
import { countLabel, formatDateTime, markingRulesText } from "../utils/format.js";
import { FINISHED_ATTEMPT_BADGES } from "./exams/labels.js";
import "./student/student.css";

// Exams open at their start time on the server without anyone doing anything;
// refreshing the list regularly makes the "Start exam" button appear on time.
const REFRESH_INTERVAL_MS = 30_000;

const NO_CAMERA_CHECK = { checking: false, error: null };

function ExamAction({ exam, onStart }) {
  if (exam.attemptStatus === "InProgress") {
    return (
      <>
        <Badge tone="info">In progress</Badge>
        <Link
          to={`/my-exams/${exam.examId}/take`}
          className="btn btn-primary"
          onClick={enterFullscreen}
        >
          Resume exam
        </Link>
      </>
    );
  }
  const finished = FINISHED_ATTEMPT_BADGES[exam.attemptStatus];
  if (finished) {
    const [label, tone] = finished;
    return (
      <>
        <Badge tone={tone}>{label}</Badge>
        {exam.resultsPublished ? (
          <Link to="/my-results" className="btn">
            View result
          </Link>
        ) : (
          <span className="small muted">Result not published yet</span>
        )}
      </>
    );
  }
  if (exam.status === "Active") {
    return (
      <button type="button" className="btn btn-primary" onClick={onStart}>
        Start exam
      </button>
    );
  }
  if (exam.status === "Upcoming") {
    return <span className="muted">Starts {formatDateTime(exam.startAtUtc)}</span>;
  }
  return <Badge tone="danger">Missed</Badge>;
}

function ExamCard({ exam, onStart }) {
  return (
    <article className="card exam-card">
      <div className="card-header">
        <div>
          <h2>{exam.title}</h2>
          <span className="small muted">{exam.subjectName}</span>
        </div>
        <Badge>{exam.status}</Badge>
      </div>
      {exam.description && <p className="exam-description">{exam.description}</p>}
      <dl className="exam-facts">
        <div>
          <dt>Starts</dt>
          <dd>{formatDateTime(exam.startAtUtc)}</dd>
        </div>
        <div>
          <dt>Ends</dt>
          <dd>{formatDateTime(exam.endAtUtc)}</dd>
        </div>
        <div>
          <dt>Duration</dt>
          <dd>
            {exam.durationMinutes
              ? countLabel(exam.durationMinutes, "minute")
              : "Until the exam ends"}
          </dd>
        </div>
        <div>
          <dt>Marks</dt>
          <dd>
            {exam.totalMarks} (pass mark {exam.passingMarks})
          </dd>
        </div>
        <div>
          <dt>Questions</dt>
          <dd>{exam.questionCount}</dd>
        </div>
      </dl>
      <div className="actions">
        <ExamAction exam={exam} onStart={onStart} />
      </div>
    </article>
  );
}

function StartModal({ exam, consent, onConsentChange, cameraCheck, onCancel, onConfirm }) {
  const needsConsent = Boolean(exam?.requireCamera) && !consent;
  return (
    <Modal
      open={Boolean(exam)}
      title={exam ? `Start "${exam.title}"?` : "Start exam"}
      onClose={onCancel}
      footer={
        <>
          <button type="button" className="btn" onClick={onCancel}>
            Cancel
          </button>
          <button
            type="button"
            className="btn btn-primary"
            onClick={onConfirm}
            disabled={cameraCheck.checking || needsConsent || !FULLSCREEN_SUPPORTED}
          >
            {cameraCheck.checking ? "Checking camera..." : "Start exam"}
          </button>
        </>
      }
    >
      {exam && (
        <div className="stack">
          <p>
            {exam.durationMinutes
              ? `You will have ${countLabel(exam.durationMinutes, "minute")}, but the exam closes at ${formatDateTime(exam.endAtUtc)} at the latest.`
              : `You can work until the exam closes at ${formatDateTime(exam.endAtUtc)}.`}
          </p>
          <ul className="rules">
            <li>
              The timer runs on the server. When time is up, your exam is submitted automatically,
              even if you close the browser.
            </li>
            <li>Your answers are saved automatically as you go. You can submit only once.</li>
            <li>{markingRulesText(exam)}</li>
            <li>The exam opens in full screen. Please stay in full screen until you submit.</li>
            <li>
              If you leave the exam window or full screen, the paper is blurred until you choose to
              return. The timer keeps running.
            </li>
            <li>
              If the internet drops, the timer keeps running. Keep the tab open: your answers wait
              on this device and are sent when the connection returns. Only answers that reach the
              server before the end count.
            </li>
            {exam.requireCamera && (
              <li>
                Your webcam is recorded in short video clips (no sound) from start to submit. Only
                your examiner and admins can watch them, and they never change your marks. Allow the
                camera when the browser asks; the questions stay hidden while it is off.
              </li>
            )}
            {exam.requireCamera && (
              <li>
                Your browser also checks the camera for your face and for a phone: keep your face in
                view, look at the screen and keep phones away. The checks run on your device and
                upload no extra pictures. Anything unusual is noted for your examiner to review; it
                never changes your marks.
              </li>
            )}
            {Boolean(exam.aiSnapshotIntervalSeconds) && (
              <li>
                AI review is on for this exam: every {exam.aiSnapshotIntervalSeconds} seconds one
                webcam snapshot is also sent to an AI service (Claude, by Anthropic), which checks
                it for a phone, another person, notes or another screen. ExamSphere does not keep
                the snapshots. Anything it flags is noted for your examiner to review; it never
                changes your marks.
              </li>
            )}
            <li>
              Tab switches, leaving the window, leaving full screen, and copy, paste or right-click
              attempts are recorded for your examiner to review. They do not change your marks.
            </li>
          </ul>
          {exam.requireCamera && (
            <label className="checkbox-item">
              <input
                type="checkbox"
                checked={consent}
                onChange={(event) => onConsentChange(event.target.checked)}
              />
              I agree that my webcam is recorded during this exam
              {Boolean(exam.aiSnapshotIntervalSeconds) &&
                " and that snapshots are checked by an AI service"}
              .
            </label>
          )}
          {!FULLSCREEN_SUPPORTED && (
            <div className="alert alert-error" role="alert">
              {FULLSCREEN_UNSUPPORTED}
            </div>
          )}
          {cameraCheck.error && (
            <div className="alert alert-error" role="alert">
              {cameraCheck.error} Your attempt has not started yet, but the exam still closes at{" "}
              {formatDateTime(exam.endAtUtc)}.
            </div>
          )}
        </div>
      )}
    </Modal>
  );
}

export default function MyExamsPage() {
  const { data: exams, error, loading, refreshing, reload } = useApi("/student/exams");
  const [examToStart, setExamToStart] = useState(null);
  const [consent, setConsent] = useState(false);
  const [cameraCheck, setCameraCheck] = useState(NO_CAMERA_CHECK);
  // The Start click whose camera check is running. Cancelling or leaving the page clears it,
  // so a camera answer that arrives afterwards cannot start the exam.
  const pendingStartRef = useRef(null);
  const navigate = useNavigate();

  useEffect(() => {
    const timer = setInterval(reload, REFRESH_INTERVAL_MS);
    return () => clearInterval(timer);
  }, [reload]);

  useEffect(() => {
    return () => {
      pendingStartRef.current = null;
    };
  }, []);

  function chooseExam(exam) {
    setConsent(false);
    setCameraCheck(NO_CAMERA_CHECK);
    setExamToStart(exam);
  }

  function cancelStart() {
    pendingStartRef.current = null;
    setExamToStart(null);
  }

  async function startExam() {
    const exam = examToStart;
    enterFullscreen(); // must happen inside the click; the exam screen keeps the same page
    if (exam.requireCamera) {
      // Ask for the camera before the attempt (and its timer) starts.
      const thisStart = {};
      pendingStartRef.current = thisStart;
      setCameraCheck({ checking: true, error: null });
      const status = await requestCameraPermission();
      if (pendingStartRef.current !== thisStart) {
        return; // cancelled, or the page was left, during the check
      }
      if (status !== "on") {
        setCameraCheck({ checking: false, error: CAMERA_HELP[status] });
        return;
      }
    }
    navigate(`/my-exams/${exam.examId}/take`);
  }

  if (loading) {
    return <Loading />;
  }

  return (
    <>
      <PageHeader
        title="My exams"
        subtitle="Exams assigned to you. Times are shown in your local time zone."
      >
        <button type="button" className="btn" onClick={reload} disabled={refreshing}>
          {refreshing ? "Refreshing..." : "Refresh"}
        </button>
      </PageHeader>
      <ErrorAlert error={error} />
      {exams?.length === 0 && (
        <EmptyState title="No exams assigned yet">
          Exams appear here when your examiner assigns and publishes them.
        </EmptyState>
      )}
      <div className="grid-2">
        {exams?.map((exam) => (
          <ExamCard key={exam.examId} exam={exam} onStart={() => chooseExam(exam)} />
        ))}
      </div>
      <StartModal
        exam={examToStart}
        consent={consent}
        onConsentChange={setConsent}
        cameraCheck={cameraCheck}
        onCancel={cancelStart}
        onConfirm={startExam}
      />
    </>
  );
}
