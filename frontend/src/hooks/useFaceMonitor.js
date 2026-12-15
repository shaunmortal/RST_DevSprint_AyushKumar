import { useEffect, useRef, useState } from "react";

import { loadDetectors } from "../proctoring/faceDetectors.js";
import {
  applyFaceCheck,
  applyPhoneCheck,
  FACE_CHECK_MS,
  faceStatus,
  INITIAL_FACE_STATE,
  PHONE_CHECK_MS,
} from "../proctoring/faceRules.js";
import { createActivityReporter } from "./useExamMonitor.js";

// AI face and phone checks on the webcam, for exams that require the camera. The detection runs
// in this browser: only the resulting events are sent, never an extra picture. Like every other
// monitoring signal, the events are for the examiner to review and never change marks. If the
// checks cannot run, that is recorded once and the exam goes on without them.

/** What the student sees next to the camera preview, by status. Stored with each event too. */
export const FACE_CHECK_TEXT = {
  starting: "Starting face check...",
  ok: "Face check on",
  FaceMissing: "We can't see your face",
  MultipleFaces: "More than one person in view",
  LookingAway: "Please look at your screen",
  PhoneDetected: "Phone in view",
  off: "Face check unavailable",
};

// The API keeps details up to 500 characters; library error messages can be longer.
const MAX_REASON_LENGTH = 400;

const DETAILS = {
  FaceMissing: "No face was visible on the camera.",
  MultipleFaces: "More than one face was visible on the camera.",
  LookingAway:
    "The head stayed turned away from the screen, or down, compared with the exam start.",
};

function detailsFor({ eventType, score }) {
  return eventType === "PhoneDetected"
    ? `A phone was seen on the camera (confidence ${Math.round(score * 100)}%).`
    : DETAILS[eventType];
}

function reasonOf(error) {
  return error instanceof Error
    ? `${error.name}: ${error.message}`.slice(0, MAX_REASON_LENGTH)
    : "the detection files could not be downloaded";
}

/**
 * Checks the camera until the returned stop() is called. getStream() gives the camera stream, or
 * null while the camera is off; onStatus(status) receives the status after every change.
 */
function startFaceChecks({ attemptId, getStream, onStatus }) {
  const reporter = createActivityReporter(attemptId, "face");
  // Never shown: it only feeds the camera frames to the detectors.
  const video = document.createElement("video");
  video.muted = true;
  video.playsInline = true;
  let rules = INITIAL_FACE_STATE;
  let detectors = null;
  let timers = [];
  let running = true;

  function stopChecks() {
    running = false;
    timers.forEach(clearInterval);
    detectors?.close();
    detectors = null;
  }

  /** The checks cannot run on this device: record it once, tell the student, carry on without. */
  function turnOff(error) {
    if (!running) {
      return;
    }
    stopChecks();
    onStatus("off");
    reporter.report({
      eventType: "FaceCheckOff",
      details: `Face and phone checks could not run on this device (${reasonOf(error)}).`,
      warningShown: FACE_CHECK_TEXT.off,
      clientTime: new Date().toISOString(),
    });
  }

  /** Points the hidden video at the current camera stream. True when it has a frame to check. */
  function frameReady() {
    const stream = getStream();
    if (video.srcObject === stream) {
      return stream !== null && video.readyState >= HTMLMediaElement.HAVE_CURRENT_DATA;
    }
    video.srcObject = stream; // null while the camera is off: nothing to check until it is back
    if (stream) {
      // An AbortError only means a newer stream (or the stop) interrupted it before it played.
      video.play().catch((error) => {
        if (error.name !== "AbortError") {
          turnOff(error);
        }
      });
    }
    return false;
  }

  function report(event) {
    reporter.report({
      eventType: event.eventType,
      details: detailsFor(event),
      warningShown: FACE_CHECK_TEXT[event.eventType],
      durationSeconds: event.durationSeconds,
      clientTime: new Date().toISOString(),
    });
  }

  /** Runs one check: detect(rules, now) returns { state, events } from the rules. */
  function check(detect) {
    if (!running || !frameReady()) {
      return;
    }
    try {
      const result = detect(rules, performance.now());
      rules = result.state;
      result.events.forEach(report);
      onStatus(faceStatus(rules));
    } catch (error) {
      turnOff(error); // e.g. the graphics context was lost
    }
  }

  frameReady(); // start playing now, so the first check has a frame
  loadDetectors().then((loaded) => {
    if (!running) {
      loaded.close(); // stopped while loading
      return;
    }
    detectors = loaded;
    onStatus("ok");
    timers = [
      setInterval(
        () => check((state, now) => applyFaceCheck(state, loaded.detectFaces(video, now), now)),
        FACE_CHECK_MS,
      ),
      setInterval(
        () => check((state, now) => applyPhoneCheck(state, loaded.detectPhone(video, now), now)),
        PHONE_CHECK_MS,
      ),
    ];
  }, turnOff);
  window.addEventListener("online", reporter.retry);

  return () => {
    stopChecks();
    video.pause();
    video.srcObject = null;
    reporter.stop();
    window.removeEventListener("online", reporter.retry);
  };
}

/**
 * Runs the face and phone checks while `enabled` (the exam requires the camera and is in
 * progress) on `stream`, the camera stream (null while the camera is off). Returns the status for
 * FACE_CHECK_TEXT: "starting", "ok", the event type going on, or "off"; null when not enabled.
 */
export function useFaceMonitor({ attemptId, enabled, stream }) {
  const [status, setStatus] = useState("starting");
  const streamRef = useRef(stream);

  useEffect(() => {
    streamRef.current = stream;
  }, [stream]);

  useEffect(() => {
    if (!enabled) {
      return undefined;
    }
    // StrictMode runs this twice in development: the first session stops before its models load.
    return startFaceChecks({ attemptId, getStream: () => streamRef.current, onStatus: setStatus });
  }, [attemptId, enabled]);

  return enabled ? status : null;
}
