import assert from "node:assert/strict";
import { describe, test } from "node:test";

import {
  readEventBackup,
  readOfflineSince,
  writeEventBackup,
  writeOfflineSince,
} from "./activityBackup.js";

/** A Map with the three Storage methods the backup uses. */
function fakeStorage() {
  const map = new Map();
  return {
    getItem: (key) => (map.has(key) ? map.get(key) : null),
    setItem: (key, value) => map.set(key, String(value)),
    removeItem: (key) => map.delete(key),
    size: () => map.size,
  };
}

describe("event backup", () => {
  test("unsent events survive a reload in order", () => {
    const storage = fakeStorage();
    const events = [{ eventType: "TabHidden" }, { eventType: "Copy" }];
    writeEventBackup(7, "browser", events, storage);
    assert.deepEqual(readEventBackup(7, "browser", storage), events);
    assert.deepEqual(readEventBackup(8, "browser", storage), []);
  });

  test("each monitor keeps its own events, so none is sent twice", () => {
    const storage = fakeStorage();
    writeEventBackup(7, "browser", [{ eventType: "TabHidden" }], storage);
    writeEventBackup(7, "face", [{ eventType: "PhoneDetected" }], storage);
    assert.deepEqual(readEventBackup(7, "browser", storage), [{ eventType: "TabHidden" }]);
    assert.deepEqual(readEventBackup(7, "face", storage), [{ eventType: "PhoneDetected" }]);
  });

  test("an empty queue removes the entry and unreadable data counts as none", () => {
    const storage = fakeStorage();
    writeEventBackup(7, "browser", [{ eventType: "Paste" }], storage);
    writeEventBackup(7, "browser", [], storage);
    assert.equal(storage.size(), 0);
    storage.setItem("invigilo.attempt.7.events.browser", "{not json");
    assert.deepEqual(readEventBackup(7, "browser", storage), []);
  });
});

describe("offline time backup", () => {
  test("the moment the device went offline survives a reload until cleared", () => {
    const storage = fakeStorage();
    assert.equal(readOfflineSince(7, storage), null);
    writeOfflineSince(7, 1_700_000_000_000, storage);
    assert.equal(readOfflineSince(7, storage), 1_700_000_000_000);
    writeOfflineSince(7, null, storage);
    assert.equal(readOfflineSince(7, storage), null);
  });
});
