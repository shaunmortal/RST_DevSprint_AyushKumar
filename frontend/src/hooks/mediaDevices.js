// Opening the camera and the microphone, shared by the pre-exam system check and the exam's
// recorder. One request asks for both, so the browser shows a single permission prompt.

export const MEDIA_SUPPORTED = Boolean(navigator.mediaDevices?.getUserMedia);

const VIDEO_CONSTRAINTS = {
  width: { ideal: 320 },
  height: { ideal: 240 },
  frameRate: { ideal: 12, max: 15 },
};

// The browser's own processing keeps echo from the speakers and steady noise such as fans out of
// the microphone level that the voice check measures.
const AUDIO_CONSTRAINTS = { echoCancellation: true, noiseSuppression: true };

/** "blocked" (permission refused), "missing" (no device) or "failed" (e.g. in use elsewhere). */
export function failureStatus(error) {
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

/** Opens the camera and the microphone. Resolves to { stream } or { error }; never rejects. */
export async function openMedia() {
  try {
    const stream = await navigator.mediaDevices.getUserMedia({
      video: VIDEO_CONSTRAINTS,
      audio: AUDIO_CONSTRAINTS,
    });
    return { stream };
  } catch (error) {
    return { error };
  }
}

/** The live track of this kind ("video" or "audio"), or undefined. */
export function liveTrack(stream, kind) {
  return stream?.getTracks().find((track) => track.kind === kind && track.readyState === "live");
}
