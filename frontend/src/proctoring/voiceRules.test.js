import assert from "node:assert/strict";
import { describe, test } from "node:test";

import {
  applyVoiceSample,
  INITIAL_VOICE_STATE,
  isVoiceLevel,
  noiseBaseline,
  speechBandLevel,
  VOICE_SAMPLE_MS,
} from "./voiceRules.js";

/** Runs one sample per VOICE_SAMPLE_MS; `pattern` is a string of "v" (voice) and "." (quiet). */
function run(pattern, { state = INITIAL_VOICE_STATE, from = 0 } = {}) {
  return [...pattern].reduce(
    (result, mark, index) => {
      const now = from + (index + 1) * VOICE_SAMPLE_MS;
      const next = applyVoiceSample(result.state, mark === "v", now);
      return { state: next.state, events: [...result.events, ...next.events], now };
    },
    { state, events: [], now: from },
  );
}

describe("speechBandLevel", () => {
  test("averages only the bins between 300 and 3400 Hz", () => {
    // 16 kHz sample rate, 8 bins of 1 kHz each: bins 0 to 3 cover 0-4 kHz.
    const bins = Uint8Array.from([200, 100, 100, 100, 0, 0, 0, 0]);
    assert.equal(speechBandLevel(bins, 16_000), 100);
  });

  test("is 0 for silence", () => {
    assert.equal(speechBandLevel(new Uint8Array(512), 48_000), 0);
  });
});

describe("noiseBaseline and isVoiceLevel", () => {
  test("measures the room and counts only clearly louder sound as a voice", () => {
    const baseline = noiseBaseline([10, 20, 30]);
    assert.equal(baseline, 20);
    assert.equal(isVoiceLevel(25, baseline), false);
    assert.equal(isVoiceLevel(60, baseline), true);
    assert.equal(noiseBaseline([]), 0);
  });
});

describe("applyVoiceSample", () => {
  test("ignores a cough or a short word", () => {
    assert.equal(run("vvv.............").events.length, 0);
  });

  test("records one event when voice adds up to 2 s within 4 s", () => {
    const { events, state } = run("vvvv.vvvv");
    assert.equal(events.length, 1);
    assert.equal(events[0].eventType, "VoiceDetected");
    assert.equal(events[0].durationSeconds, 2);
    assert.equal(state.active, true);
  });

  test("records a long conversation once, and a new one after 5 s of quiet", () => {
    const talking = "vvvvvvvv";
    const first = run(`${talking}.v.v.v.v.v.v.v.v${talking}`);
    assert.equal(first.events.length, 1);

    const quiet = run(".".repeat(20), { state: first.state, from: first.now });
    assert.equal(quiet.state.active, false);
    const second = run(talking, { state: quiet.state, from: quiet.now });
    assert.equal(second.events.length, 1);
  });
});
