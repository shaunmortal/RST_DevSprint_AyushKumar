import { useState } from "react";

import { useAuth } from "../../auth/authContext.js";
import { ErrorAlert } from "../../components/ui.jsx";
import { FULLSCREEN_SUPPORTED, FULLSCREEN_UNSUPPORTED } from "../../hooks/useExamMonitor.js";
import { useIdentityCapture } from "../../hooks/useIdentityCapture.js";
import { useMicrophoneCheck } from "../../hooks/useMicrophoneCheck.js";
import { POSES } from "../../proctoring/poseRules.js";
import { countLabel, formatDateTime, markingRulesText } from "../../utils/format.js";
import { ExamShell } from "./ExamMessages.jsx";
import { SystemCheck } from "./SystemCheck.jsx";

// The screen between "Start exam" on the exam list and the paper: the candidate's details, the
// instructions and a declaration and, for camera exams, the system check with the identity photos.

const DECLARATION =
  "I have read the instructions. I understand that my camera, microphone and activity are monitored and recorded during this examination.";

function CandidateDetails({ exam }) {
  const { user } = useAuth();
  const rows = [
    ["Candidate", user.fullName],
    ["Email", user.email],
    ["Examination", exam.title],
    ["Subject", exam.subjectName],
    [
      "Duration",
      exam.durationMinutes ? countLabel(exam.durationMinutes, "minute") : "Until the exam closes",
    ],
    ["Exam window", `${formatDateTime(exam.startAtUtc)} to ${formatDateTime(exam.endAtUtc)}`],
    ["Questions", exam.questionCount],
    ["Marks", `${exam.totalMarks} (pass mark ${exam.passingMarks})`],
    ["Marking", markingRulesText(exam)],
  ];
  return (
    <section className="card" aria-labelledby="candidate-details">
      <h2 id="candidate-details">Candidate details</h2>
      <dl className="exam-facts pre-exam-facts">
        {rows.map(([label, value]) => (
          <div key={label}>
            <dt>{label}</dt>
            <dd>{value}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}

/**
 * The AI review notice, or null when the exam has no AI review. It is in both the instructions and
 * the declaration, so ticking the declaration agrees to it.
 */
function aiReviewText(exam) {
  return exam.aiSnapshotIntervalSeconds
    ? `A webcam snapshot is checked by an AI service every ${exam.aiSnapshotIntervalSeconds} seconds and noted for your examiner. ExamSphere does not keep the snapshots.`
    : null;
}

function Instructions({ exam }) {
  const aiReview = aiReviewText(exam);
  return (
    <ul className="rules">
      <li>
        The timer runs on the server. When time is up, your exam is submitted automatically, even if
        you close the browser.
      </li>
      <li>Your answers are saved automatically as you go. You can submit only once.</li>
      <li>The exam opens in full screen. Stay in full screen until you submit.</li>
      <li>
        If you leave the exam window or full screen, the paper is hidden until you return. The timer
        keeps running.
      </li>
      <li>
        If the internet drops, keep the tab open: your answers wait on this device and are sent when
        the connection returns. Only answers that reach the server before the end count.
      </li>
      {exam.requireCamera && (
        <li>
          Your camera and microphone are recorded in short clips from start to submit, and the three
          identity photos taken in this check are stored with your attempt. Only your examiner and
          the administrators can see them.
        </li>
      )}
      {exam.requireCamera && (
        <li>
          During the exam your device checks the camera for your face, another person and a phone,
          and the microphone for speech. Talking is not permitted. These checks run on your device;
          anything unusual is recorded for your examiner to review and never changes your marks by
          itself.
        </li>
      )}
      {aiReview && (
        <li>
          {aiReview} The AI service (Claude, by Anthropic) looks for a phone, another person, notes
          or another screen; anything it flags is for your examiner to review and never changes your
          marks by itself.
        </li>
      )}
      <li>
        Tab switches, leaving the window or full screen, and copy, paste or right-click attempts are
        recorded for your examiner to review.
      </li>
    </ul>
  );
}

/** The exam window closes at the same time for everyone, however long the check takes. */
function timingText(exam) {
  if (exam.attemptStatus === "InProgress") {
    return "Your exam is in progress and its timer is running. Complete the check to return to the paper.";
  }
  return `The examination closes at ${formatDateTime(exam.endAtUtc)}. Time spent on this check counts towards the time available to you.`;
}

/** Ready to start: what is still missing, or null. */
function missingStep({ declared, exam, media, mic, identity, photosNeeded }) {
  if (!FULLSCREEN_SUPPORTED) {
    return FULLSCREEN_UNSUPPORTED;
  }
  if (exam.requireCamera) {
    if (media.status !== "on") {
      return "Allow the camera and the microphone to continue.";
    }
    if (mic.phase !== "done") {
      return "Wait for the microphone check to finish.";
    }
    if (photosNeeded && POSES.some((pose) => !identity.photos[pose])) {
      return "Take the three identity photos to continue.";
    }
  }
  return declared ? null : "Tick the declaration to continue.";
}

/**
 * The pre-exam screen. `media` comes from useMediaCheck; `onEnter({ photos, baseline })` starts or
 * resumes the attempt. `photosNeeded` is false on a resume whose photos are already stored.
 */
export function PreExamCheck({ exam, media, photosNeeded, entering, error, onEnter }) {
  const [declared, setDeclared] = useState(false);
  const cameraStream = exam.requireCamera ? media.stream : null;
  const mic = useMicrophoneCheck(cameraStream);
  const identity = useIdentityCapture({ stream: cameraStream, photosNeeded });
  const missing = missingStep({ declared, exam, media, mic, identity, photosNeeded });
  const resuming = exam.attemptStatus === "InProgress";
  const aiReview = aiReviewText(exam);

  return (
    <ExamShell>
      <div className="pre-exam stack">
        <header>
          <h1>{exam.title}</h1>
          <p className="muted">
            {exam.requireCamera
              ? "Check your details, read the instructions and complete the system check."
              : "Check your details and read the instructions."}
          </p>
        </header>
        <CandidateDetails exam={exam} />
        {exam.requireCamera && (
          <SystemCheck media={media} mic={mic} identity={identity} photosNeeded={photosNeeded} />
        )}
        <section className="card stack" aria-labelledby="exam-instructions">
          <h2 id="exam-instructions">Instructions</h2>
          <Instructions exam={exam} />
          <label className="checkbox-item">
            <input
              type="checkbox"
              checked={declared}
              onChange={(event) => setDeclared(event.target.checked)}
            />
            {DECLARATION}
            {aiReview && ` ${aiReview}`}
          </label>
        </section>
        <section className="card stack pre-exam-start" aria-label="Start">
          <p>{timingText(exam)}</p>
          <ErrorAlert error={error} />
          <p className="small muted" aria-live="polite">
            {missing ?? "All checks are complete."}
          </p>
          <div className="actions">
            <button
              type="button"
              className="btn btn-primary"
              disabled={missing !== null || entering}
              onClick={() => onEnter({ photos: identity.photos, baseline: mic.baseline })}
            >
              {entering ? "Opening the paper..." : resuming ? "Resume exam" : "Start exam"}
            </button>
          </div>
        </section>
      </div>
    </ExamShell>
  );
}
