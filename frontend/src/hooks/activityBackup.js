// Monitoring events this device could not send yet, and the moment it went offline, kept in
// localStorage per attempt. Without this, a reload or a closed tab while offline would lose both,
// so the examiner would never see the tab switches made offline or the lost connection itself.

const eventsKey = (attemptId, channel) => `invigilo.attempt.${attemptId}.events.${channel}`;
const offlineKey = (attemptId) => `invigilo.attempt.${attemptId}.offlineSince`;

/**
 * The events kept for `attemptId` by one reporter `channel` (each monitor sends its own events),
 * oldest first; [] when none or unreadable.
 */
export function readEventBackup(attemptId, channel, storage = globalThis.localStorage) {
  try {
    const events = JSON.parse(storage.getItem(eventsKey(attemptId, channel)));
    return Array.isArray(events) ? events : [];
  } catch {
    return [];
  }
}

/** Keeps `events` for `attemptId` and `channel`, or removes the entry when there are none. */
export function writeEventBackup(attemptId, channel, events, storage = globalThis.localStorage) {
  try {
    if (events.length === 0) {
      storage.removeItem(eventsKey(attemptId, channel));
    } else {
      storage.setItem(eventsKey(attemptId, channel), JSON.stringify(events));
    }
  } catch {
    // storage full or blocked: the events are still sent from memory while the page stays open
  }
}

/** When this device went offline during the attempt (ms since epoch), or null. */
export function readOfflineSince(attemptId, storage = globalThis.localStorage) {
  try {
    const since = Number(storage.getItem(offlineKey(attemptId)));
    return Number.isFinite(since) && since > 0 ? since : null;
  } catch {
    return null;
  }
}

/** Keeps the moment the device went offline, or clears it with null. */
export function writeOfflineSince(attemptId, since, storage = globalThis.localStorage) {
  try {
    if (since === null) {
      storage.removeItem(offlineKey(attemptId));
    } else {
      storage.setItem(offlineKey(attemptId), String(since));
    }
  } catch {
    // storage full or blocked: the offline time is still kept in memory
  }
}
