// Pure rules for the identity photos taken before the exam: which way the head is turned, how long
// the candidate has held the asked pose, and whether the camera picture is too dark to use.
// Nothing here loads MediaPipe or touches the DOM, so Node can test it.
//
// The numbers are calibration knobs, like the ones in faceRules.js. A photo that the rules cannot
// confirm can still be taken by hand, so a camera that reads the pose badly never blocks the exam.

import { headPose } from "./faceRules.js";

/** The three photos, in the order the candidate is asked for them. */
export const POSES = ["Centre", "Left", "Right"];

export const POSE_PROMPTS = {
  Centre: "Look straight at the camera",
  Left: "Turn your head slightly to the left",
  Right: "Turn your head slightly to the right",
};

/** How long the asked pose must be held before the photo is taken. */
export const HOLD_MS = 1000;

/** After this long on one photo, the candidate may take it by hand. */
export const MANUAL_CAPTURE_AFTER_MS = 10_000;

/** Head turn in eye distances (see headPose): at most this for Centre, between these for Left/Right. */
const CENTRE_MAX_YAW = 0.12;
const TURN_MIN_YAW = 0.15;
const TURN_MAX_YAW = 0.7;

/** Average brightness (0-255) and its spread below which the lens is covered or the room too dark. */
const MIN_BRIGHTNESS = 22;
const MIN_BRIGHTNESS_SPREAD = 5;

/**
 * Whether the yaw matches the pose. The detector sees the camera image unmirrored, so the nose moves
 * to the right of the eyes (positive yaw) when the candidate turns to their own left.
 */
function matchesPose(pose, yaw) {
  if (pose === "Centre") {
    return Math.abs(yaw) <= CENTRE_MAX_YAW;
  }
  const turn = pose === "Left" ? yaw : -yaw;
  return turn >= TURN_MIN_YAW && turn <= TURN_MAX_YAW;
}

/**
 * What the camera shows for one photo: "dark" (covered lens or no light), "noFace", "manyFaces",
 * "turn" (one face, not in the asked pose) or "ok". `faces` as from detectFaces().
 */
export function poseStatus({ faces, clear }, pose) {
  if (!clear) {
    return "dark";
  }
  if (faces.length === 0) {
    return "noFace";
  }
  if (faces.length > 1) {
    return "manyFaces";
  }
  const head = headPose(faces[0].keypoints);
  return head && matchesPose(pose, head.yaw) ? "ok" : "turn";
}

export const INITIAL_HOLD = { since: null };

/**
 * One sample for the current photo. Returns { hold, status, progress, ready }: progress goes from
 * 0 to 1 while the pose is held, and ready is true once it was held for HOLD_MS without a break.
 */
export function holdPose(hold, sample, pose, now) {
  const status = poseStatus(sample, pose);
  if (status !== "ok") {
    return { hold: INITIAL_HOLD, status, progress: 0, ready: false };
  }
  const since = hold.since ?? now;
  const progress = Math.min(1, (now - since) / HOLD_MS);
  return { hold: { since }, status, progress, ready: progress >= 1 };
}

/**
 * Whether a small RGBA frame (e.g. 32x24 pixels from a canvas) shows enough light and detail for a
 * face to be seen. A covered lens gives a dark or flat picture.
 */
export function isFrameClear(rgba) {
  const pixelCount = rgba.length / 4;
  if (pixelCount === 0) {
    return false;
  }
  const luma = Array.from({ length: pixelCount }, (_, index) => {
    const offset = index * 4;
    return 0.299 * rgba[offset] + 0.587 * rgba[offset + 1] + 0.114 * rgba[offset + 2];
  });
  const mean = luma.reduce((sum, value) => sum + value, 0) / pixelCount;
  const variance = luma.reduce((sum, value) => sum + (value - mean) ** 2, 0) / pixelCount;
  return mean >= MIN_BRIGHTNESS && Math.sqrt(variance) >= MIN_BRIGHTNESS_SPREAD;
}
