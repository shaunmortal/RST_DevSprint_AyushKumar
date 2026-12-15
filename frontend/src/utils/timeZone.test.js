import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { fromZonedInputValue, resolveTimeZone, toZonedInputValue } from "./timeZone.js";

const STEP_MS = 15 * 60 * 1000; // every quarter of an hour...
const WINDOW_MS = 4 * 60 * 60 * 1000; // ...from 4 hours before a change to 4 hours after it
const BROWSER_TIME_ZONE = new Intl.DateTimeFormat().resolvedOptions().timeZone;

function toUtc(value, timeZone) {
  return fromZonedInputValue(value, timeZone).toISOString();
}

describe("resolveTimeZone", () => {
  test("keeps a valid IANA name as it was configured", () => {
    assert.equal(resolveTimeZone("Asia/Kolkata"), "Asia/Kolkata");
    assert.equal(resolveTimeZone("UTC"), "UTC");
  });

  test("falls back to the browser's zone when the name is empty or invalid", () => {
    assert.equal(resolveTimeZone(undefined), BROWSER_TIME_ZONE);
    assert.equal(resolveTimeZone(""), BROWSER_TIME_ZONE);
    assert.equal(resolveTimeZone("Mars/Olympus_Mons"), BROWSER_TIME_ZONE);
  });
});

describe("toZonedInputValue", () => {
  test("shows a UTC time as the wall-clock time of the zone", () => {
    assert.equal(toZonedInputValue("2026-12-16T04:30:00Z", "Asia/Kolkata"), "2026-12-16T10:00");
    assert.equal(toZonedInputValue("2026-12-15T20:00:00.758Z", "Asia/Kolkata"), "2026-12-16T01:30");
  });

  test("returns an empty value when there is no time", () => {
    assert.equal(toZonedInputValue(null, "Asia/Kolkata"), "");
  });

  test("uses the offset in force on that date", () => {
    // New York moves from EST (UTC-5) to EDT (UTC-4) at 02:00 on 8 March 2026.
    assert.equal(toZonedInputValue("2026-03-08T06:59:00Z", "America/New_York"), "2026-03-08T01:59");
    assert.equal(toZonedInputValue("2026-03-08T07:00:00Z", "America/New_York"), "2026-03-08T03:00");
  });
});

describe("fromZonedInputValue", () => {
  test("reads the typed time in the zone and returns UTC", () => {
    assert.equal(toUtc("2026-12-16T10:00", "Asia/Kolkata"), "2026-12-16T04:30:00.000Z");
    assert.equal(toUtc("2026-12-16T10:00", "UTC"), "2026-12-16T10:00:00.000Z");
  });

  test("uses winter time in winter and summer time in summer", () => {
    assert.equal(toUtc("2026-01-15T09:00", "Europe/London"), "2026-01-15T09:00:00.000Z");
    assert.equal(toUtc("2026-07-15T09:00", "Europe/London"), "2026-07-15T08:00:00.000Z");
  });

  test("is exact right next to a daylight-saving change", () => {
    // Berlin moves from CET (UTC+1) to CEST (UTC+2) at 02:00 on 29 March 2026.
    assert.equal(toUtc("2026-03-29T01:59", "Europe/Berlin"), "2026-03-29T00:59:00.000Z");
    assert.equal(toUtc("2026-03-29T03:00", "Europe/Berlin"), "2026-03-29T01:00:00.000Z");
  });

  test("moves a time skipped when the clocks go forward by the jump", () => {
    // 02:30 does not exist in New York on 8 March 2026; it is read as 03:30 EDT.
    assert.equal(toUtc("2026-03-08T02:30", "America/New_York"), "2026-03-08T07:30:00.000Z");
    // 02:30 does not exist in Sydney on 4 October 2026; it is read as 03:30 AEDT.
    assert.equal(toUtc("2026-10-04T02:30", "Australia/Sydney"), "2026-10-03T16:30:00.000Z");
  });

  test("takes the first of a time that happens twice when the clocks go back", () => {
    // 01:30 happens first in EDT (UTC-4), then in EST (UTC-5) in New York on 1 November 2026.
    assert.equal(toUtc("2026-11-01T01:30", "America/New_York"), "2026-11-01T05:30:00.000Z");
    // 02:30 happens first in CEST (UTC+2), then in CET (UTC+1) in Berlin on 25 October 2026.
    assert.equal(toUtc("2026-10-25T02:30", "Europe/Berlin"), "2026-10-25T00:30:00.000Z");
  });

  test("gives back the same input value for every quarter hour around each change", () => {
    const changes = [
      ["America/New_York", "2026-03-08T07:00:00Z"],
      ["America/New_York", "2026-11-01T06:00:00Z"],
      ["Europe/Berlin", "2026-10-25T01:00:00Z"],
      ["Australia/Sydney", "2026-04-04T16:00:00Z"],
      ["Australia/Lord_Howe", "2026-10-03T15:30:00Z"],
    ];
    for (const [timeZone, change] of changes) {
      const changeMs = Date.parse(change);
      for (let utcMs = changeMs - WINDOW_MS; utcMs <= changeMs + WINDOW_MS; utcMs += STEP_MS) {
        const value = toZonedInputValue(new Date(utcMs).toISOString(), timeZone);
        const again = toZonedInputValue(toUtc(value, timeZone), timeZone);
        assert.equal(again, value, `${timeZone} ${value}`);
      }
    }
  });

  test("returns an invalid date when the input is empty", () => {
    assert.ok(Number.isNaN(fromZonedInputValue("", "Asia/Kolkata").getTime()));
  });
});
