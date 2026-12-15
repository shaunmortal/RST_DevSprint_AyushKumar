import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { countStates, paletteLabel, questionState } from "./questionStatus.js";

describe("questionState", () => {
  test("a question never shown is not visited, a shown one without an answer is not answered", () => {
    assert.equal(questionState({ answered: false, marked: false, visited: false }), "not-visited");
    assert.equal(questionState({ answered: false, marked: false, visited: true }), "not-answered");
  });

  test("an answer counts even when this tab never showed the question", () => {
    assert.equal(questionState({ answered: true, marked: false, visited: false }), "answered");
  });

  test("a mark shows with or without an answer", () => {
    assert.equal(questionState({ answered: false, marked: true, visited: true }), "marked");
    assert.equal(questionState({ answered: true, marked: true, visited: true }), "answered-marked");
  });
});

describe("countStates", () => {
  test("counts every state, zeros included", () => {
    const counts = countStates(["answered", "marked", "answered", "not-visited"]);

    assert.deepEqual(counts, {
      "not-visited": 1,
      "not-answered": 0,
      answered: 2,
      marked: 1,
      "answered-marked": 0,
    });
  });
});

describe("paletteLabel", () => {
  test("names the number and the state for screen readers", () => {
    assert.equal(paletteLabel(3, "answered-marked"), "Question 3, answered, marked for review");
    assert.equal(paletteLabel(4, "marked"), "Question 4, not answered, marked for review");
  });
});
