import { useEffect, useRef, useState } from "react";

import { useAuth } from "../../auth/authContext.js";
import { Modal } from "../../components/ui.jsx";
import { CAMERA_HELP } from "../../hooks/useCameraRecorder.js";
import { FULLSCREEN_SUPPORTED, FULLSCREEN_UNSUPPORTED } from "../../hooks/useExamMonitor.js";
import { FACE_CHECK_TEXT } from "../../hooks/useFaceMonitor.js";
import { countLabel, formatCountdown } from "../../utils/format.js";

// Badge tones for the face check status; anything the student should fix is a calm warning.
const FACE_CHECK_TONES = { ok: "success", starting: "muted", off: "muted" };

const AWAY_TEXT = {
  tab: "You switched to another tab or app.",
  focus: "The exam window lost focus.",
};

function fullscreenText(missing) {
  if (!FULLSCREEN_SUPPORTED) {
    return `off. ${FULLSCREEN_UNSUPPORTED}`;
  }
  return missing ? "off" : "on";
}

function cameraText(status) {
  if (status === "on") {
    return "recording";
  }
  if (status === "starting") {
    return "starting...";
  }
  return CAMERA_HELP[status] ? `off. ${CAMERA_HELP[status]}` : "off";
}

/** Shown instead of the exam after the page was changed outside the app. */
export function TamperedPaper({ reason }) {
  return (
    <div className="exam-alerts">
      <div className="alert alert-error" role="alert">
        <strong>Paper tampered.</strong> The exam page was changed outside the app, for example with
        DevTools or a browser extension ({reason}) This was recorded for your examiner. Your saved
        answers and the timer are safe on the server.
      </div>
      <button type="button" className="btn btn-primary" onClick={() => window.location.reload()}>
        Load the original paper
      </button>
    </div>
  );
}

/**
 * Hides the paper behind a blurred backdrop until the student is back on it: in this window, in
 * full screen and, when the exam requires it, with the camera recording.
 * `camera` is null when the exam does not require the camera.
 */
export function PaperLock({ open, lock, camera, remainingMs, onSubmit }) {
  const cameraOff = camera !== null && camera.status !== "on";
  // A camera or browser that cannot be fixed must not trap the student: they can still submit.
  const cameraBroken = cameraOff && Boolean(CAMERA_HELP[camera.status]);
  const stuck = cameraBroken || !FULLSCREEN_SUPPORTED;

  function handleReturn() {
    lock.unlock(); // enters full screen, which the browser allows only inside this click
    if (cameraOff) {
      camera.start();
    }
  }

  return (
    <Modal
      open={open}
      title="Paper locked"
      className="paper-lock"
      blocking
      footer={
        <>
          {stuck && (
            <button type="button" className="btn" onClick={onSubmit}>
              Submit exam
            </button>
          )}
          <button
            type="button"
            className="btn btn-primary"
            onClick={handleReturn}
            disabled={camera?.status === "starting"}
          >
            Return to the exam
          </button>
        </>
      }
    >
      <p>
        {lock.awayReason && `${AWAY_TEXT[lock.awayReason]} `}The questions stay hidden until you
        return. The timer keeps running: <strong>{formatCountdown(remainingMs / 1000)}</strong>{" "}
        left.
      </p>
      <ul className="lock-checklist">
        <li className={lock.fullscreenMissing ? "missing" : "ok"}>
          Full screen: {fullscreenText(lock.fullscreenMissing)}
        </li>
        {camera && (
          <li className={cameraOff ? "missing" : "ok"}>Camera: {cameraText(camera.status)}</li>
        )}
      </ul>
      <p className="small muted">
        Leaving the exam for more than 2 seconds is recorded for your examiner.
        {lock.count > 0 && ` You have left the paper ${countLabel(lock.count, "time")}.`}
      </p>
    </Modal>
  );
}

/** The student's own camera, so they can see what is being recorded. */
export function CameraPreview({ stream }) {
  const videoRef = useRef(null);

  useEffect(() => {
    videoRef.current.srcObject = stream;
  }, [stream]);

  return (
    <div className="camera-preview" title="Your camera is recorded for your examiner">
      <video ref={videoRef} autoPlay muted playsInline aria-label="Your camera" />
      <span className="camera-rec">REC</span>
    </div>
  );
}

/** The live result of the face and phone checks, next to the camera preview. */
export function FaceCheckStatus({ status }) {
  return (
    <output
      className={`badge badge-${FACE_CHECK_TONES[status] ?? "warning"}`}
      aria-live="polite"
      title="Checked on this device. Anything unusual is noted for your examiner to review; it never changes your marks."
    >
      {FACE_CHECK_TEXT[status]}
    </output>
  );
}

const LEVEL_MAX = 255;
const LEVEL_REFRESH_MS = 250;

/** "Microphone: on" with a level bar, next to the camera preview. `voice` from useVoiceMonitor. */
export function MicrophoneStatus({ voice }) {
  const [level, setLevel] = useState(0);
  const { levelRef, micOn } = voice;

  // Its own timer, so the level bar redraws without redrawing the whole exam screen.
  useEffect(() => {
    const timer = setInterval(() => setLevel(levelRef.current), LEVEL_REFRESH_MS);
    return () => clearInterval(timer);
  }, [levelRef]);

  return (
    <div className="mic-status small">
      <output aria-live="polite">Microphone: {micOn ? "on" : "off"}</output>
      <meter
        className="level-bar"
        min={0}
        max={LEVEL_MAX}
        value={micOn ? level : 0}
        aria-label="Microphone level"
      />
    </div>
  );
}

/** Says that webcam snapshots go to an AI service while the server's AI review is on. */
export function AiReviewNotice({ seconds }) {
  return (
    <p className="small muted ai-review-notice">
      AI review: a webcam snapshot is checked by an AI service every {seconds} seconds and noted for
      your examiner. ExamSphere does not keep the snapshots.
    </p>
  );
}

const WATERMARK_REPEATS = 12;

/**
 * A faint "name · email · attempt" repeated over the paper. It cannot stop a phone photo of the
 * screen, but a leaked photo shows whose paper it was. Hidden from screen readers.
 */
export function Watermark({ attemptId }) {
  const { user } = useAuth();
  const text = `${user.fullName} · ${user.email} · Attempt #${attemptId}`;
  return (
    <div className="watermark" aria-hidden="true">
      {Array.from({ length: WATERMARK_REPEATS }, (_, index) => (
        <span key={index}>{text}</span>
      ))}
    </div>
  );
}
