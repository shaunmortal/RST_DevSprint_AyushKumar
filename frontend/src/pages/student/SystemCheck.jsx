import { useEffect, useRef } from "react";

import { FACE_TEXT } from "../../hooks/useIdentityCapture.js";
import { MEDIA_HELP } from "../../hooks/useMediaCheck.js";
import { formatCountdown } from "../../utils/format.js";
import { IdentityPhotos } from "./IdentityPhotos.jsx";

// The system check of a camera exam: live preview, checklist and the microphone level.

const LEVEL_MAX = 255;

function CheckRow({ label, state, children }) {
  const stateText = { passed: "Passed", failed: "Failed", pending: "Checking" }[state];
  return (
    <li className={`check-row check-${state}`}>
      <span className="check-label">{label}</span>
      <span className="check-state">{stateText}</span>
      <span className="check-detail small">{children}</span>
    </li>
  );
}

function rowState(passed, failed) {
  if (passed) {
    return "passed";
  }
  return failed ? "failed" : "pending";
}

function LivePreview({ stream }) {
  const videoRef = useRef(null);
  useEffect(() => {
    videoRef.current.srcObject = stream;
  }, [stream]);
  return (
    <div className="check-preview">
      <video ref={videoRef} autoPlay muted playsInline aria-label="Your camera" />
    </div>
  );
}

function LevelBar({ level }) {
  return (
    <meter
      className="level-bar"
      min={0}
      max={LEVEL_MAX}
      value={level}
      aria-label="Microphone level"
    />
  );
}

function micDetail(mic) {
  if (mic.phase === "failed") {
    return "The microphone level cannot be read in this browser.";
  }
  if (mic.phase === "measuring") {
    return `Please stay silent for 3 seconds. Measuring the room's noise: ${formatCountdown(Math.ceil(mic.remainingMs / 1000))}`;
  }
  return "Room noise measured.";
}

/** `media` from useMediaCheck, `mic` from useMicrophoneCheck, `identity` from useIdentityCapture. */
export function SystemCheck({ media, mic, identity, photosNeeded }) {
  const on = media.status === "on";
  const mediaFailed = media.status !== "on" && media.status !== "starting";
  const faceSeen = identity.status === "ok" || identity.status === "turn";
  const faceFailed = ["dark", "noFace", "manyFaces"].includes(identity.status);

  return (
    <section className="card stack" aria-labelledby="system-check">
      <h2 id="system-check">System check</h2>
      <div className="system-check">
        {on ? <LivePreview stream={media.stream} /> : <div className="check-preview" />}
        <div className="stack">
          <ul className="check-list" aria-live="polite">
            <CheckRow label="Camera" state={rowState(on, mediaFailed)}>
              {on ? "Camera on." : MEDIA_HELP[media.status]}
            </CheckRow>
            <CheckRow
              label="Microphone"
              state={rowState(on && mic.phase === "done", mediaFailed || mic.phase === "failed")}
            >
              {on ? micDetail(mic) : MEDIA_HELP[media.status]}
            </CheckRow>
            <CheckRow label="Face" state={rowState(on && faceSeen, on && faceFailed)}>
              {on ? FACE_TEXT[identity.status] : "Waiting for the camera."}
            </CheckRow>
          </ul>
          {on && <LevelBar level={mic.level} />}
          <div className="actions">
            {mediaFailed && (
              <button type="button" className="btn btn-sm" onClick={media.retry}>
                Run check again
              </button>
            )}
            {on && mic.phase === "done" && (
              <button type="button" className="btn btn-sm" onClick={mic.measureAgain}>
                Measure room noise again
              </button>
            )}
          </div>
        </div>
      </div>
      {on && photosNeeded && <IdentityPhotos identity={identity} />}
      {on && !photosNeeded && (
        <p className="small muted">Your identity photos were already taken for this attempt.</p>
      )}
    </section>
  );
}
