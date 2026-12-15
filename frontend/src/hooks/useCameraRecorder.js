import { useCallback, useEffect, useRef, useState } from "react";

import { api } from "../api/client.js";

// Webcam recording for exams that require it. The camera is recorded in back-to-back clips of
// about 30 seconds. Each clip is a complete, playable file that is uploaded as soon as it ends,
// so a lost connection or a closed tab costs at most one clip. Clips recorded while offline wait
// in memory and are sent when the connection returns. Like the other monitoring signals, the
// video is evidence for the examiner to review; it never changes marks.

const CLIP_MS = 30_000;
const MIN_CLIP_MS = 1000;
const MAX_CLIP_MS = 120_000; // the server's limit; background tabs can stretch a clip past 30 s
const RETRY_DELAY_MS = 5000;
// getUserMedia can wait forever on a prompt that is ignored or dismissed (Firefox keeps it pending).
const START_TIMEOUT_MS = 15_000;
const MAX_QUEUED_CLIPS = 20; // about 10 minutes of video; the oldest clips are dropped first
const BITS_PER_SECOND = 120_000; // about 450 KB per clip, light enough for a weak connection
const VIDEO_CONSTRAINTS = {
  width: { ideal: 320 },
  height: { ideal: 240 },
  frameRate: { ideal: 12, max: 15 },
};
const MIME_TYPES = ["video/webm;codecs=vp8", "video/webm", "video/mp4"];

const CAMERA_SUPPORTED =
  Boolean(navigator.mediaDevices?.getUserMedia) && typeof MediaRecorder !== "undefined";
// The first format this browser can record, or undefined when it cannot record video at all.
const MIME_TYPE = CAMERA_SUPPORTED
  ? MIME_TYPES.find((type) => MediaRecorder.isTypeSupported(type))
  : undefined;

/** What the student can do when the camera cannot record, by status. */
export const CAMERA_HELP = {
  blocked:
    "Camera access is blocked. Allow the camera for this site (camera icon in the address bar), then try again.",
  missing: "No camera was found. Connect a camera, then try again.",
  failed: "The camera could not be started. Close other apps that use it, then try again.",
  prompt:
    "The camera has not started yet. Allow it if the browser asks (camera icon in the address bar), then try again.",
  unsupported: "This browser cannot record video. Use a recent Chrome, Edge or Firefox.",
};

/** "blocked" (permission refused), "missing" (no camera) or "failed" (e.g. in use elsewhere). */
function failureStatus(error) {
  switch (error?.name) {
    case "NotAllowedError":
    case "SecurityError":
      return "blocked";
    case "NotFoundError":
    case "OverconstrainedError":
      return "missing";
    default:
      return "failed";
  }
}

/** Opens the camera. Resolves to { stream } or { error }; never rejects. */
async function openCamera() {
  try {
    return { stream: await navigator.mediaDevices.getUserMedia({ video: VIDEO_CONSTRAINTS }) };
  } catch (error) {
    return { error };
  }
}

/** Shows the browser's camera prompt now (e.g. before an exam starts). Resolves to the status. */
export async function requestCameraPermission() {
  if (!MIME_TYPE) {
    return "unsupported";
  }
  const { stream, error } = await openCamera();
  stream?.getTracks().forEach((track) => track.stop());
  return error ? failureStatus(error) : "on";
}

/** Uploads clips one at a time, oldest first. Network failures are retried. */
function createClipUploader(attemptId) {
  let queue = [];
  let sending = false;
  let closed = false;
  let retryTimer = null;

  async function drain() {
    if (sending || closed) {
      return;
    }
    sending = true;
    while (queue.length > 0 && !closed) {
      const clip = queue[0];
      const query = new URLSearchParams({
        startedAt: clip.startedAt,
        durationMs: String(clip.durationMs),
      });
      try {
        await api(`/student/attempts/${attemptId}/camera-clips?${query}`, {
          method: "POST",
          body: clip.blob,
        });
        queue = queue.filter((item) => item !== clip);
      } catch (error) {
        if (error.status === 0 || error.status === 429 || error.status >= 500) {
          clearTimeout(retryTimer);
          retryTimer = setTimeout(drain, RETRY_DELAY_MS);
          break;
        }
        // 409: the attempt no longer accepts video; 422: its recording limit is reached. No later
        // clip can be stored, so stop sending (the camera stays on). Other errors drop one clip.
        closed = error.status === 409 || error.status === 422;
        queue = closed ? [] : queue.filter((item) => item !== clip);
      }
    }
    sending = false;
  }

  return {
    add(clip) {
      if (!closed) {
        queue = [...queue, clip].slice(-MAX_QUEUED_CLIPS);
        drain();
      }
    },
    retry: drain,
  };
}

/**
 * Records `stream` in back-to-back clips and passes each finished clip to `onClip`. Clips are
 * time-stamped with `serverNow()`, not the device clock. Returns stop().
 */
function recordClips(stream, mimeType, serverNow, onClip) {
  let stopped = false;
  let timer = null;
  let recorder = null;

  function startClip() {
    let chunks = [];
    const startedAt = new Date(serverNow()).toISOString();
    const startedMs = performance.now();
    recorder = new MediaRecorder(stream, { mimeType, videoBitsPerSecond: BITS_PER_SECOND });
    recorder.ondataavailable = (event) => {
      chunks = event.data.size > 0 ? [...chunks, event.data] : chunks;
    };
    recorder.onstop = () => {
      const durationMs = Math.round(performance.now() - startedMs);
      if (chunks.length > 0 && durationMs >= MIN_CLIP_MS) {
        const blob = new Blob(chunks, { type: mimeType });
        onClip({ blob, startedAt, durationMs: Math.min(durationMs, MAX_CLIP_MS) });
      }
      if (!stopped && stream.active) {
        startClip();
      }
    };
    recorder.start();
    timer = setTimeout(() => recorder.stop(), CLIP_MS);
  }

  startClip();
  return () => {
    stopped = true;
    clearTimeout(timer);
    if (recorder.state !== "inactive") {
      recorder.stop(); // the last, shorter clip is still uploaded
    }
  };
}

/** Best effort: a missing camera also shows up as a gap in the clips. */
function reportCameraOff(attemptId, details) {
  api(`/student/attempts/${attemptId}/activity`, {
    method: "POST",
    body: { eventType: "CameraOff", details, clientTime: new Date().toISOString() },
  }).catch(() => {});
}

const OFF = { status: "off", stream: null };
const STARTING = { status: "starting", stream: null };
const PROMPT = { status: "prompt", stream: null };
const UNSUPPORTED = { status: "unsupported", stream: null };

/**
 * Records the webcam while `enabled` (the exam requires it and is in progress). `serverNow`
 * returns the server time in ms (useServerCountdown) and must be a stable function.
 * Returns { status, stream, start }. status: "off" | "starting" | "on" | "blocked" | "missing" |
 * "failed" | "prompt" (no answer from the browser yet) | "unsupported". `stream` feeds the
 * self-view. `start` retries after a failure; call it from a click so the browser can show its
 * permission prompt.
 */
export function useCameraRecorder({ attemptId, enabled, serverNow }) {
  const [camera, setCamera] = useState(STARTING);
  const sessionRef = useRef(null); // { stream, stopRecording } while recording
  const enabledRef = useRef(enabled);
  const uploaderRef = useRef(null);

  const stop = useCallback(() => {
    const session = sessionRef.current;
    sessionRef.current = null;
    if (session) {
      session.stopRecording();
      session.stream.getTracks().forEach((track) => track.stop());
    }
  }, []);

  /** Handles the browser's answer to openCamera(): starts recording or reports the failure. */
  const handleOpened = useCallback(
    ({ stream, error }) => {
      if (!enabledRef.current || sessionRef.current) {
        // Ended meanwhile, or another open already won: a late answer changes nothing.
        stream?.getTracks().forEach((track) => track.stop());
        return;
      }
      if (error) {
        setCamera({ status: failureStatus(error), stream: null });
        reportCameraOff(attemptId, `The camera could not be started (${error.name}).`);
        return;
      }
      uploaderRef.current ??= createClipUploader(attemptId);
      let stopRecording;
      try {
        stopRecording = recordClips(stream, MIME_TYPE, serverNow, uploaderRef.current.add);
      } catch {
        // The browser cannot record this stream: say so instead of "starting" forever.
        stream.getTracks().forEach((track) => track.stop());
        setCamera({ status: "failed", stream: null });
        return;
      }
      sessionRef.current = { stream, stopRecording };
      // The camera was unplugged, turned off by the system or its permission was revoked.
      stream.getVideoTracks()[0].addEventListener("ended", () => {
        if (sessionRef.current?.stream === stream) {
          stop();
          setCamera(OFF);
          reportCameraOff(attemptId, "The camera stopped during the exam.");
        }
      });
      setCamera({ status: "on", stream });
    },
    [attemptId, serverNow, stop],
  );

  /** Opens the camera. Still "starting" after START_TIMEOUT_MS: "prompt", so the student can act. */
  const open = useCallback(() => {
    const timer = setTimeout(
      () => setCamera((current) => (current.status === "starting" ? PROMPT : current)),
      START_TIMEOUT_MS,
    );
    // A late answer is still used: an Allow after the timeout starts recording.
    openCamera().then((result) => {
      clearTimeout(timer);
      handleOpened(result);
    });
  }, [handleOpened]);

  const start = useCallback(() => {
    if (MIME_TYPE && !sessionRef.current) {
      setCamera(STARTING);
      open();
    }
  }, [open]);

  useEffect(() => {
    enabledRef.current = enabled;
    if (!enabled || !MIME_TYPE) {
      return undefined;
    }
    open();
    const retryUploads = () => uploaderRef.current?.retry();
    window.addEventListener("online", retryUploads);
    return () => {
      window.removeEventListener("online", retryUploads);
      enabledRef.current = false; // a camera that opens after this (e.g. after unmount) is closed
      stop(); // also turns the camera light off after submitting
    };
  }, [enabled, open, stop]);

  if (!enabled) {
    return { ...OFF, start };
  }
  if (!MIME_TYPE) {
    return { ...UNSUPPORTED, start };
  }
  return { ...camera, start };
}
