import { useEffect, useState } from "react";

import { api, ApiError } from "../api/client.js";

// Optional AI review of the webcam, for exams that require the camera when the server has it on.
// Every few seconds one small frame is sent to the API, which has an AI service check it and never
// stores it. Anything the AI flags is noted for the examiner and never changes marks. A snapshot
// that cannot be sent is skipped: the exam never waits for it.

const FRAME_WIDTH = 320; // 320 x 240 from the 4:3 camera; plenty for the AI, about 15 KB as JPEG
const JPEG_QUALITY = 0.7;
// The review is off on the server, or the attempt is closed: nothing more will be accepted.
const STOP_STATUSES = new Set([404, 409]);

/** The current frame of `video` as a JPEG blob, or null when the camera has no frame yet. */
function captureFrame(video, canvas) {
  if (video.readyState < HTMLMediaElement.HAVE_CURRENT_DATA || video.videoWidth === 0) {
    return Promise.resolve(null);
  }
  canvas.width = FRAME_WIDTH;
  canvas.height = Math.round((FRAME_WIDTH * video.videoHeight) / video.videoWidth);
  canvas.getContext("2d").drawImage(video, 0, 0, canvas.width, canvas.height);
  return new Promise((resolve) => canvas.toBlob(resolve, "image/jpeg", JPEG_QUALITY));
}

/**
 * Sends a snapshot of `stream` every `intervalSeconds` until the returned stop() is called.
 * onStopped() is called when it stops for good on its own: the server refused, or no video plays.
 */
function startSnapshots({ attemptId, stream, intervalSeconds, onStopped }) {
  // Never shown: it only feeds the camera frames to the canvas.
  const video = document.createElement("video");
  video.muted = true;
  video.playsInline = true;
  video.srcObject = stream;
  const canvas = document.createElement("canvas");
  const controller = new AbortController();
  let sending = false;

  async function send() {
    if (sending) {
      return; // the previous snapshot is still uploading on a slow connection
    }
    sending = true;
    try {
      const frame = await captureFrame(video, canvas);
      if (frame) {
        const form = new FormData();
        form.append("snapshot", frame, "snapshot.jpg");
        await api(`/student/attempts/${attemptId}/ai-snapshots`, {
          method: "POST",
          body: form,
          signal: controller.signal,
        });
      }
    } catch (error) {
      // Anything else (429, 503, offline) only skips this snapshot; the next one goes on time.
      if (error instanceof ApiError && STOP_STATUSES.has(error.status)) {
        stop();
        onStopped();
      }
    } finally {
      sending = false;
    }
  }

  const timer = setInterval(send, intervalSeconds * 1000);
  // An AbortError only means stop() interrupted it; any other error leaves no frame to send.
  video.play().catch((error) => {
    if (error.name !== "AbortError") {
      stop();
      onStopped();
    }
  });

  function stop() {
    clearInterval(timer);
    controller.abort();
    video.pause();
    video.srcObject = null;
  }

  return stop;
}

/**
 * Sends webcam snapshots for the server's AI review while `stream` (the camera stream, null while
 * the camera is off) is live. `intervalSeconds` comes from the attempt and is null when the review
 * is off. Returns true while snapshots are being sent.
 */
export function useAiSnapshots({ attemptId, stream, intervalSeconds }) {
  const [stopped, setStopped] = useState(false);
  const running = Boolean(stream && intervalSeconds) && !stopped;

  useEffect(() => {
    if (!running) {
      return undefined;
    }
    return startSnapshots({
      attemptId,
      stream,
      intervalSeconds,
      onStopped: () => setStopped(true),
    });
  }, [attemptId, stream, intervalSeconds, running]);

  return running;
}
