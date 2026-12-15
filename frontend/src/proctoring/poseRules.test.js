import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { HOLD_MS, holdPose, INITIAL_HOLD, isFrameClear, poseStatus } from "./poseRules.js";

const EYE_DISTANCE = 60;

/** One face with level eyes; the nose is placed `yaw` eye distances beside their middle. */
function face(yaw = 0) {
  return {
    score: 0.95,
    keypoints: [
      { x: 100, y: 100 },
      { x: 100 + EYE_DISTANCE, y: 100 },
      { x: 130 + yaw * EYE_DISTANCE, y: 140 },
    ],
  };
}

const seen = (faces) => ({ faces, clear: true });

/** An RGBA frame of `count` pixels whose grey values come from `valueAt(index)`. */
function frame(count, valueAt) {
  return Uint8ClampedArray.from({ length: count * 4 }, (_, offset) =>
    offset % 4 === 3 ? 255 : valueAt(Math.floor(offset / 4)),
  );
}

describe("poseStatus", () => {
  test("accepts a face looking straight at the camera as Centre only", () => {
    assert.equal(poseStatus(seen([face(0.05)]), "Centre"), "ok");
    assert.equal(poseStatus(seen([face(0.05)]), "Left"), "turn");
    assert.equal(poseStatus(seen([face(0.05)]), "Right"), "turn");
  });

  test("tells a turn to the candidate's left from a turn to their right", () => {
    assert.equal(poseStatus(seen([face(0.3)]), "Left"), "ok");
    assert.equal(poseStatus(seen([face(-0.3)]), "Right"), "ok");
    assert.equal(poseStatus(seen([face(0.3)]), "Right"), "turn");
  });

  test("refuses a head turned so far that the face is hardly visible", () => {
    assert.equal(poseStatus(seen([face(0.9)]), "Left"), "turn");
  });

  test("reports no face, several faces and a dark picture before the pose", () => {
    assert.equal(poseStatus(seen([]), "Centre"), "noFace");
    assert.equal(poseStatus(seen([face(), face()]), "Centre"), "manyFaces");
    assert.equal(poseStatus({ faces: [face()], clear: false }, "Centre"), "dark");
  });
});

describe("holdPose", () => {
  test("is ready once the pose was held for HOLD_MS", () => {
    const first = holdPose(INITIAL_HOLD, seen([face()]), "Centre", 1000);
    const half = holdPose(first.hold, seen([face()]), "Centre", 1000 + HOLD_MS / 2);
    const done = holdPose(half.hold, seen([face()]), "Centre", 1000 + HOLD_MS);

    assert.equal(first.ready, false);
    assert.equal(half.progress, 0.5);
    assert.equal(done.ready, true);
    assert.equal(done.progress, 1);
  });

  test("starts again when the pose is lost or a second face appears", () => {
    const first = holdPose(INITIAL_HOLD, seen([face()]), "Centre", 0);
    const broken = holdPose(first.hold, seen([face(), face()]), "Centre", HOLD_MS / 2);
    const again = holdPose(broken.hold, seen([face()]), "Centre", HOLD_MS);

    assert.equal(broken.status, "manyFaces");
    assert.deepEqual(broken.hold, INITIAL_HOLD);
    assert.equal(again.ready, false);
  });
});

describe("isFrameClear", () => {
  test("accepts a lit picture with detail", () => {
    assert.equal(isFrameClear(frame(768, (index) => 60 + (index % 50))), true);
  });

  test("refuses a covered lens, a dark room and an empty frame", () => {
    assert.equal(isFrameClear(frame(768, () => 128)), false); // flat: something covers the lens
    assert.equal(isFrameClear(frame(768, (index) => index % 10)), false); // too dark
    assert.equal(isFrameClear(new Uint8ClampedArray(0)), false);
  });
});
