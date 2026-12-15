import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { createEventQueue, MAX_UNSENT_PER_TYPE } from "./eventQueue.js";

const settle = () => new Promise((resolve) => setTimeout(resolve, 30));

/** A queue whose server answers with `statuses` in turn (null: accepted), then accepts everything. */
function setUp({ stored = [], statuses = [], always = null } = {}) {
  const sent = [];
  const answers = [...statuses];
  let saved = stored;
  const queue = createEventQueue({
    load: () => stored,
    save: (events) => {
      saved = events;
    },
    send: async (event) => {
      const status = always ?? answers.shift() ?? null;
      if (status !== null) {
        throw Object.assign(new Error("refused"), { status });
      }
      sent.push(event.eventType);
    },
    retryMs: 1,
  });
  return { queue, sent, saved: () => saved.map((event) => event.eventType) };
}

describe("event queue", () => {
  test("sends the events an earlier visit left, oldest first", async () => {
    const { sent, saved } = setUp({
      stored: [{ eventType: "PhoneDetected" }, { eventType: "MultipleFaces" }],
    });
    await settle();
    assert.deepEqual(sent, ["PhoneDetected", "MultipleFaces"]);
    assert.deepEqual(saved(), []);
  });

  for (const status of [0, 401, 429, 503]) {
    test(`keeps an event refused with ${status} and sends it later, in order`, async () => {
      const { queue, sent, saved } = setUp({ statuses: [status] });
      queue.report({ eventType: "Copy" });
      queue.report({ eventType: "TabHidden" });
      await settle();
      assert.deepEqual(sent, ["Copy", "TabHidden"]);
      assert.deepEqual(saved(), []);
    });
  }

  test("skips only the event the server can never accept", async () => {
    const { queue, sent } = setUp({ statuses: [400] });
    queue.report({ eventType: "Copy" });
    queue.report({ eventType: "TabHidden" });
    await settle();
    assert.deepEqual(sent, ["TabHidden"]);
  });

  test("drops everything once the attempt is finished", async () => {
    const { queue, sent, saved } = setUp({ always: 409 });
    queue.report({ eventType: "Copy" });
    queue.report({ eventType: "TabHidden" });
    await settle();
    assert.deepEqual(sent, []);
    assert.deepEqual(saved(), []);
  });

  test("a held-down key cannot push a tab switch out of the queue", async () => {
    const { queue, saved } = setUp({ always: 429 });
    for (let i = 0; i < 500; i += 1) {
      queue.report({ eventType: "Copy" });
    }
    queue.report({ eventType: "TabHidden" });
    await settle();
    queue.stop();
    assert.equal(saved().length, MAX_UNSENT_PER_TYPE + 1);
    assert.equal(saved().at(-1), "TabHidden");
  });

  test("after stop it sends nothing, and unsent events stay stored for the next visit", async () => {
    const { queue, sent, saved } = setUp({ stored: [{ eventType: "VoiceDetected" }] });
    queue.stop();
    queue.report({ eventType: "Copy" });
    await settle();
    assert.deepEqual(sent, []);
    assert.deepEqual(saved(), ["VoiceDetected"]);
  });
});
