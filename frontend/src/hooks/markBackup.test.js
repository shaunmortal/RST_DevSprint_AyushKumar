import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { restoreMarks } from "./markBackup.js";

describe("restoreMarks", () => {
  const questions = [
    { questionId: 1, markedForReview: true },
    { questionId: 2, markedForReview: false },
    { questionId: 3, markedForReview: false },
  ];

  test("marks this device could not send yet win over the server's marks", () => {
    assert.deepEqual([...restoreMarks(questions, { 1: false, 2: true })], [2]);
  });

  test("without unsent marks the server's marks are shown", () => {
    assert.deepEqual([...restoreMarks(questions, {})], [1]);
  });
});
