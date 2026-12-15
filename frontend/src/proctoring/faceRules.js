// Pure rules for the in-browser face and phone checks: they turn noisy detector results, one check
// at a time, into a few events for the examiner. Nothing here loads MediaPipe, so Node can test it.
//
// Every number below is a calibration knob. Real cameras, rooms and students differ, so expect to
// tune them; the events are review signals for the examiner, never automatic penalties.

/** How often the face is checked and how often a phone is looked for. */
export const FACE_CHECK_MS = 1000;
export const PHONE_CHECK_MS = 2000;

/** No face, or a head turned away, must last this long before it is recorded. */
export const FACE_MISSING_MS = 4000;
export const LOOKING_AWAY_MS = 4000;

/** Two or more faces must be seen in this many checks in a row. */
export const MULTIPLE_FACES_CHECKS = 2;

/** A phone counts when its score reaches PHONE_MIN_SCORE in PHONE_HITS of the last PHONE_WINDOW_CHECKS checks. */
export const PHONE_MIN_SCORE = 0.5;
export const PHONE_HITS = 2;
export const PHONE_WINDOW_CHECKS = 3;

/** Clean checks in a row that end an episode, so one long episode is recorded once. */
export const CLEAN_CHECKS_TO_END = 3;

/** Single-face frames whose median pose becomes the student's own "looking at the screen" pose. */
export const CALIBRATION_FRAMES = 5;
/** Detector confidence a frame needs to be used for the calibration. */
export const CALIBRATION_MIN_SCORE = 0.8;

/** Head turn either way, and head drop, beyond the calibrated pose that count as looking away. In eye distances. */
export const MAX_YAW = 0.3;
export const MAX_PITCH_DOWN = 0.12;

/** How each event type starts. toleratedMisses lets "2 of the last 3" survive one clean check. */
const START_RULES = {
  FaceMissing: { minMs: FACE_MISSING_MS, minHits: 1, toleratedMisses: 0 },
  MultipleFaces: { minMs: 0, minHits: MULTIPLE_FACES_CHECKS, toleratedMisses: 0 },
  LookingAway: { minMs: LOOKING_AWAY_MS, minHits: 1, toleratedMisses: 0 },
  PhoneDetected: {
    minMs: 0,
    minHits: PHONE_HITS,
    toleratedMisses: PHONE_WINDOW_CHECKS - PHONE_HITS,
  },
};

/** What the student is told while an episode is going on, most serious first. */
const STATUS_ORDER = ["PhoneDetected", "MultipleFaces", "FaceMissing", "LookingAway"];

// since: the first bad check of the run; hits/misses: bad checks so far and clean checks in a row;
// active: the event was sent and the episode is still going on.
const IDLE = { since: null, hits: 0, misses: 0, active: false };

export const INITIAL_FACE_STATE = {
  calibration: { samples: [], baseline: null },
  episodes: Object.fromEntries(Object.keys(START_RULES).map((type) => [type, IDLE])),
};

/**
 * Head pose from the first three BlazeFace keypoints (right eye, left eye, nose tip), in eye
 * distances. yaw: how far the nose sits beside the middle of the eyes (0 when facing the camera).
 * pitch: how far it sits below the eye line (larger when looking down). Both are measured along the
 * eye line, so a tilted head gives the same values. Null when the eyes coincide.
 */
export function headPose([rightEye, leftEye, nose]) {
  const eyeX = leftEye.x - rightEye.x;
  const eyeY = leftEye.y - rightEye.y;
  const squaredEyeDistance = eyeX ** 2 + eyeY ** 2;
  if (squaredEyeDistance === 0) {
    return null;
  }
  const noseX = nose.x - (rightEye.x + leftEye.x) / 2;
  const noseY = nose.y - (rightEye.y + leftEye.y) / 2;
  return {
    yaw: (noseX * eyeX + noseY * eyeY) / squaredEyeDistance,
    pitch: (noseY * eyeX - noseX * eyeY) / squaredEyeDistance,
  };
}

function median(values) {
  const sorted = values.toSorted((a, b) => a - b);
  const middle = Math.floor(sorted.length / 2);
  return sorted.length % 2 === 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
}

/** Collects confident frames that roughly face the camera until the baseline can be set. */
function calibrate(calibration, pose, score) {
  const usable = score >= CALIBRATION_MIN_SCORE && Math.abs(pose.yaw) <= MAX_YAW;
  if (calibration.baseline || !usable) {
    return calibration;
  }
  const samples = [...calibration.samples, pose];
  if (samples.length < CALIBRATION_FRAMES) {
    return { samples, baseline: null };
  }
  const baseline = {
    yaw: median(samples.map((sample) => sample.yaw)),
    pitch: median(samples.map((sample) => sample.pitch)),
  };
  return { samples: [], baseline };
}

/** Looking up is not counted: it is what most people do while thinking. */
function isLookingAway(pose, baseline) {
  return (
    Math.abs(pose.yaw - baseline.yaw) > MAX_YAW || pose.pitch - baseline.pitch > MAX_PITCH_DOWN
  );
}

/**
 * Moves one episode on by one check. `bad` is true, false, or null when the check cannot tell (the
 * head pose needs exactly one face). Before it starts, an episode needs bad checks without a break;
 * once started, it ends only after CLEAN_CHECKS_TO_END clean checks in a row.
 */
function step(episode, bad, now, rule) {
  if (bad === null) {
    return { episode, started: false };
  }
  if (!bad) {
    const misses = episode.misses + 1;
    const limit = episode.active ? CLEAN_CHECKS_TO_END : rule.toleratedMisses + 1;
    return { episode: misses >= limit ? IDLE : { ...episode, misses }, started: false };
  }
  const since = episode.since ?? now;
  const hits = episode.hits + 1;
  const started = !episode.active && hits >= rule.minHits && now - since >= rule.minMs;
  return { episode: { since, hits, misses: 0, active: episode.active || started }, started };
}

/** Applies one check's results ({ FaceMissing: true, ... }). An event is sent when its episode starts. */
function advance(state, results, now) {
  const steps = Object.entries(results).map(([eventType, bad]) => ({
    eventType,
    ...step(state.episodes[eventType], bad, now, START_RULES[eventType]),
  }));
  const episodes = Object.fromEntries(steps.map(({ eventType, episode }) => [eventType, episode]));
  const events = steps
    .filter(({ started }) => started)
    .map(({ eventType, episode }) => ({
      eventType,
      // Sent when the episode starts, so this is how long it had lasted by then.
      durationSeconds: Math.round((now - episode.since) / 1000),
    }));
  return { state: { ...state, episodes: { ...state.episodes, ...episodes } }, events };
}

/**
 * One face check. `faces`: the detected faces as { score, keypoints: [{ x, y }, ...] } in pixels,
 * `now`: a monotonic time in ms. Returns { state, events }.
 */
export function applyFaceCheck(state, faces, now) {
  const pose = faces.length === 1 ? headPose(faces[0].keypoints) : null;
  const calibration = pose ? calibrate(state.calibration, pose, faces[0].score) : state.calibration;
  const { baseline } = calibration;
  return advance(
    { ...state, calibration },
    {
      FaceMissing: faces.length === 0,
      MultipleFaces: faces.length > 1,
      LookingAway: pose && baseline ? isLookingAway(pose, baseline) : null,
    },
    now,
  );
}

/** One phone check with the best "cell phone" score in the frame (0 when none). Returns { state, events }. */
export function applyPhoneCheck(state, phoneScore, now) {
  const result = advance(state, { PhoneDetected: phoneScore >= PHONE_MIN_SCORE }, now);
  return { ...result, events: result.events.map((event) => ({ ...event, score: phoneScore })) };
}

/** "ok", or the most serious event type whose episode was recorded and is still going on. */
export function faceStatus(state) {
  const current = STATUS_ORDER.find((type) => {
    const episode = state.episodes[type];
    return episode.active && episode.misses === 0;
  });
  return current ?? "ok";
}
