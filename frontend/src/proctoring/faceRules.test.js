import assert from "node:assert/strict";
import { describe, test } from "node:test";

import {
  applyFaceCheck,
  applyPhoneCheck,
  CALIBRATION_FRAMES,
  CLEAN_CHECKS_TO_END,
  FACE_CHECK_MS,
  faceStatus,
  headPose,
  INITIAL_FACE_STATE,
  PHONE_CHECK_MS,
} from "./faceRules.js";

const EYE_DISTANCE = 60;

/** A face with its eyes level, 60 px apart; the nose is placed by yaw and pitch in eye distances. */
function face({ yaw = 0, pitch = 0.7, score = 0.95 } = {}) {
  return {
    score,
    keypoints: [
      { x: 100, y: 100 },
      { x: 100 + EYE_DISTANCE, y: 100 },
      { x: 130 + yaw * EYE_DISTANCE, y: 100 + pitch * EYE_DISTANCE },
    ],
  };
}

const NO_FACE = [];
const ONE_FACE = [face()];
const TWO_FACES = [face(), face()];
const TURNED_AWAY = [face({ yaw: 0.5 })];

/**
 * Runs checks one interval apart, the first one `interval` after `from`. Each check is the faces of
 * a face check or the score of a phone check. Returns the final state, the events and the last time.
 */
function run(apply, checks, interval, { state = INITIAL_FACE_STATE, from = 0 } = {}) {
  return checks.reduce(
    (result, check, index) => {
      const now = from + (index + 1) * interval;
      const next = apply(result.state, check, now);
      return { state: next.state, events: [...result.events, ...next.events], now };
    },
    { state, events: [], now: from },
  );
}

const faceChecks = (checks, start) => run(applyFaceCheck, checks, FACE_CHECK_MS, start);
const phoneChecks = (scores, start) => run(applyPhoneCheck, scores, PHONE_CHECK_MS, start);
/** Continues from an earlier run. */
const after = (result) => ({ state: result.state, from: result.now });
const repeat = (count, check) => Array.from({ length: count }, () => check);
const eventTypes = (result) => result.events.map((event) => event.eventType);

/** A student calibrated while facing the camera. */
const calibrated = () => faceChecks(repeat(CALIBRATION_FRAMES, ONE_FACE));

describe("headPose", () => {
  test("is centred when the nose is below the middle of the eyes", () => {
    const pose = headPose(face({ pitch: 0.7 }).keypoints);

    assert.deepEqual(pose, { yaw: 0, pitch: 0.7 });
  });

  test("measures a turned head in eye distances, with its direction as the sign", () => {
    const left = headPose(face({ yaw: 0.4 }).keypoints);
    const right = headPose(face({ yaw: -0.4 }).keypoints);

    assert.equal(left.yaw, 0.4);
    assert.equal(right.yaw, -0.4);
  });

  test("gives the same pose for a head tilted to one side", () => {
    // The upright face rotated by 30 degrees around its right eye.
    const angle = Math.PI / 6;
    const rotate = ({ x, y }) => ({
      x: 100 + (x - 100) * Math.cos(angle) - (y - 100) * Math.sin(angle),
      y: 100 + (x - 100) * Math.sin(angle) + (y - 100) * Math.cos(angle),
    });

    const pose = headPose(face({ yaw: 0.2, pitch: 0.7 }).keypoints.map(rotate));

    assert.ok(Math.abs(pose.yaw - 0.2) < 1e-9);
    assert.ok(Math.abs(pose.pitch - 0.7) < 1e-9);
  });

  test("is null when both eyes are on the same point", () => {
    const pose = headPose([
      { x: 5, y: 5 },
      { x: 5, y: 5 },
      { x: 5, y: 9 },
    ]);

    assert.equal(pose, null);
  });
});

describe("FaceMissing", () => {
  test("is not recorded while no face has been seen for less than 4 seconds", () => {
    const result = faceChecks(repeat(4, NO_FACE));

    assert.deepEqual(result.events, []);
  });

  test("is recorded once no face has been seen for 4 seconds", () => {
    const result = faceChecks(repeat(5, NO_FACE));

    assert.deepEqual(result.events, [{ eventType: "FaceMissing", durationSeconds: 4 }]);
  });

  test("needs no face on every check: a face in between starts the count again", () => {
    const result = faceChecks([...repeat(3, NO_FACE), ONE_FACE, ...repeat(3, NO_FACE)]);

    assert.deepEqual(result.events, []);
  });

  test("is recorded once per episode, even when the face shows up for a moment", () => {
    const result = faceChecks([...repeat(5, NO_FACE), ONE_FACE, ...repeat(10, NO_FACE)]);

    assert.deepEqual(eventTypes(result), ["FaceMissing"]);
  });

  test("is recorded again after the face was back for a few checks", () => {
    const episode = [...repeat(5, NO_FACE), ...repeat(CLEAN_CHECKS_TO_END, ONE_FACE)];

    const result = faceChecks([...episode, ...episode]);

    assert.deepEqual(eventTypes(result), ["FaceMissing", "FaceMissing"]);
  });
});

describe("MultipleFaces", () => {
  test("is recorded after two checks in a row with two faces", () => {
    const result = faceChecks([TWO_FACES, TWO_FACES]);

    assert.deepEqual(result.events, [{ eventType: "MultipleFaces", durationSeconds: 1 }]);
  });

  test("ignores two faces that are not seen twice in a row", () => {
    const result = faceChecks([TWO_FACES, ONE_FACE, TWO_FACES, ONE_FACE]);

    assert.deepEqual(result.events, []);
  });
});

describe("LookingAway", () => {
  test("is recorded once the head stays turned away for 4 seconds", () => {
    const start = calibrated();

    const result = faceChecks(repeat(5, TURNED_AWAY), after(start));

    assert.deepEqual(result.events, [{ eventType: "LookingAway", durationSeconds: 4 }]);
  });

  test("is recorded for looking down but not for looking up", () => {
    const start = calibrated();

    const down = faceChecks(repeat(5, [face({ pitch: 0.95 })]), after(start));
    const up = faceChecks(repeat(5, [face({ pitch: 0.4 })]), after(start));

    assert.deepEqual(eventTypes(down), ["LookingAway"]);
    assert.deepEqual(up.events, []);
  });

  test("is measured from the student's own calibrated pose", () => {
    // A camera placed low and to one side: this is how the student looks at the screen.
    const usual = [face({ yaw: 0.25, pitch: 1 })];
    const calibratedOnUsual = faceChecks(repeat(CALIBRATION_FRAMES, usual));

    const own = faceChecks(repeat(10, usual), after(calibratedOnUsual));
    const frontal = faceChecks(repeat(10, usual), after(calibrated()));

    assert.deepEqual(own.events, []);
    assert.deepEqual(eventTypes(frontal), ["LookingAway"]);
  });

  test("is not calibrated on frames where the head is turned away", () => {
    // Looking aside at the start must not make looking at the screen count as looking away.
    const start = faceChecks([...repeat(3, TURNED_AWAY), ...repeat(CALIBRATION_FRAMES, ONE_FACE)]);

    const result = faceChecks(repeat(10, ONE_FACE), after(start));

    assert.deepEqual(result.events, []);
  });

  test("is not judged before enough confident frames calibrated the pose", () => {
    const start = faceChecks(repeat(10, [face({ score: 0.6 })]));

    const result = faceChecks(repeat(5, TURNED_AWAY), after(start));

    assert.deepEqual(result.events, []);
  });

  test("keeps counting through checks that do not show exactly one face", () => {
    const start = calibrated();

    const result = faceChecks(
      [TURNED_AWAY, NO_FACE, TURNED_AWAY, NO_FACE, TURNED_AWAY],
      after(start),
    );

    assert.deepEqual(result.events, [{ eventType: "LookingAway", durationSeconds: 4 }]);
  });
});

describe("PhoneDetected", () => {
  test("is recorded when a phone is seen in 2 of the last 3 checks, with its score", () => {
    const result = phoneChecks([0.7, 0.1, 0.8]);

    assert.deepEqual(result.events, [
      { eventType: "PhoneDetected", durationSeconds: 4, score: 0.8 },
    ]);
  });

  test("ignores a phone seen once in 3 checks", () => {
    const result = phoneChecks([0.9, 0.1, 0.1, 0.9]);

    assert.deepEqual(result.events, []);
  });

  test("ignores scores under the threshold", () => {
    const result = phoneChecks([0.49, 0.49, 0.49]);

    assert.deepEqual(result.events, []);
  });

  test("is recorded once while the phone stays in view", () => {
    const result = phoneChecks(repeat(20, 0.9));

    assert.deepEqual(eventTypes(result), ["PhoneDetected"]);
  });
});

describe("faceStatus", () => {
  test("is ok until an episode is recorded", () => {
    const shortGap = faceChecks(repeat(3, NO_FACE));

    assert.equal(faceStatus(INITIAL_FACE_STATE), "ok");
    assert.equal(faceStatus(shortGap.state), "ok");
  });

  test("names the recorded episode while it goes on, and is ok once the face is back", () => {
    const missing = faceChecks(repeat(5, NO_FACE));

    const back = faceChecks([ONE_FACE], after(missing));

    assert.equal(faceStatus(missing.state), "FaceMissing");
    assert.equal(faceStatus(back.state), "ok");
  });

  test("names a phone before a missing face", () => {
    const missing = faceChecks(repeat(5, NO_FACE));

    const phone = phoneChecks([0.9, 0.9], after(missing));

    assert.equal(faceStatus(phone.state), "PhoneDetected");
  });
});
