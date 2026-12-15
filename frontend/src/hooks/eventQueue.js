// Sends monitoring events one at a time, in order, and keeps the ones that could not be sent yet.
// Network and storage are passed in by the caller, so these rules are unit tested without a browser.

// Kept events are tried again this often, also when the browser never noticed it was offline.
const RETRY_MS = 5000;

// A held-down key repeats one event many times a second. Past this many unsent events of one type,
// more would tell the examiner nothing new and only delay the events behind them.
export const MAX_UNSENT_PER_TYPE = 20;

/** The same event can succeed later: offline, signed out, over the rate limit or server trouble. */
function canSucceedLater(status) {
  return status === 0 || status === 401 || status === 429 || status >= 500;
}

/**
 * A queue that starts with the events an earlier visit left (`load()`), calls `save(events)` on
 * every change and `send(event)` for one event at a time. `send` rejects with an error carrying the
 * HTTP `status` (0 when the server could not be reached).
 */
export function createEventQueue({ load, save, send, retryMs = RETRY_MS }) {
  let events = load();
  let sending = false;
  let stopped = false;
  // After the mount settles: a development double mount stops the first queue before this runs.
  let timer = setTimeout(drain, 0);

  function keep(next) {
    events = next;
    save(events);
  }

  async function drain() {
    if (sending || stopped) {
      return;
    }
    clearTimeout(timer);
    sending = true;
    while (events.length > 0) {
      if (stopped) {
        break; // the page moved on: the stored events wait for the next visit
      }
      try {
        await send(events[0]);
        keep(events.slice(1));
      } catch (error) {
        if (canSucceedLater(error.status)) {
          if (!stopped) {
            timer = setTimeout(drain, retryMs);
          }
          break;
        }
        // 409: the attempt is finished, so nothing more can be recorded. Any other refusal is final
        // for this event only.
        keep(error.status === 409 ? [] : events.slice(1));
      }
    }
    sending = false;
  }

  return {
    report(event) {
      const unsent = events.filter((kept) => kept.eventType === event.eventType).length;
      if (stopped || unsent >= MAX_UNSENT_PER_TYPE) {
        return;
      }
      keep([...events, event]);
      drain();
    },
    retry: () => drain(),
    /** Unsent events stay stored: the next visit sends them, or drops them on the server's 409. */
    stop() {
      stopped = true;
      clearTimeout(timer);
    },
  };
}
