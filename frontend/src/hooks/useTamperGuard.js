import { useEffect, useRef } from "react";

// Let React finish its own updates first (a dialog opens in an effect, after the render).
const CHECK_DELAY_MS = 400;
// A stylesheet edit (DevTools Styles pane, a user style) changes no element, so the page is also
// checked every few seconds.
const CHECK_INTERVAL_MS = 2000;
const MIN_OPACITY = 0.01;
const MIN_WATERMARK_OPACITY = 0.05;
const MIN_LOCK_BLUR_PX = 4;
const TRANSPARENT = "rgba(0, 0, 0, 0)"; // how browsers report `color: transparent`

/** The opacity `style` is painted with: 0 when it is not displayed or is invisible. */
function paintedOpacity(style) {
  return style.display === "none" || style.visibility === "hidden" ? 0 : Number(style.opacity);
}

function elementOpacity(element) {
  return element?.isConnected ? paintedOpacity(getComputedStyle(element)) : 0;
}

/** The identity text is drawn: its container and the text are shown and not transparent. */
function isWatermarkShown(root) {
  const watermark = root.querySelector(".watermark");
  const text = watermark?.firstElementChild;
  return (
    elementOpacity(watermark) * elementOpacity(text) >= MIN_WATERMARK_OPACITY &&
    getComputedStyle(text).color !== TRANSPARENT
  );
}

/** The lock and the blur behind it are shown (a backdrop the browser cannot report passes). */
function isLockShown(lock) {
  if (!lock?.open || elementOpacity(lock) < MIN_OPACITY) {
    return false;
  }
  const backdrop = getComputedStyle(lock, "::backdrop");
  const filter = backdrop.backdropFilter ?? backdrop.webkitBackdropFilter;
  if (!backdrop.display || filter === undefined) {
    return true; // no false alarm when this browser cannot report the backdrop or its blur
  }
  const blurPx = Number(/blur\(([\d.]+)px\)/.exec(filter)?.[1] ?? 0);
  return paintedOpacity(backdrop) >= MIN_OPACITY && blurPx >= MIN_LOCK_BLUR_PX;
}

/** What was changed outside the app, or null when the page is as the app rendered it. */
function findTampering(root, locked) {
  if (!root.isConnected) {
    return "The exam page was removed.";
  }
  if (!isWatermarkShown(root)) {
    return "The identity watermark was removed or hidden.";
  }
  if (locked && !isLockShown(root.querySelector("dialog.paper-lock"))) {
    return "The paper lock was removed or hidden while the paper was locked.";
  }
  return null;
}

/**
 * Detects a "tampered paper": the exam page changed outside the app, for example in DevTools or
 * by an extension, to remove the watermark or to read the questions through the paper lock.
 * Checks run shortly after any change to the page and every few seconds. onTamper(reason) runs
 * at most once.
 */
export function useTamperGuard({ rootRef, enabled, locked, onTamper }) {
  const lockedRef = useRef(locked);
  const onTamperRef = useRef(onTamper);

  useEffect(() => {
    lockedRef.current = locked;
    onTamperRef.current = onTamper;
  }, [locked, onTamper]);

  useEffect(() => {
    const root = rootRef.current;
    if (!enabled || !root) {
      return undefined;
    }
    let timer = null;
    let reported = false;
    const check = () => {
      const reason = findTampering(root, lockedRef.current);
      if (reason && !reported) {
        reported = true;
        onTamperRef.current(reason);
      }
    };
    // Every check waits for the page to settle, including the timed ones: a lock that the browser
    // closes and the app shows again must not be caught in between.
    const scheduleCheck = () => {
      clearTimeout(timer);
      timer = setTimeout(check, CHECK_DELAY_MS);
    };
    const observer = new MutationObserver(scheduleCheck);
    observer.observe(document.body, {
      subtree: true,
      childList: true,
      attributes: true,
      attributeFilter: ["style", "class", "open", "hidden"],
    });
    const interval = setInterval(scheduleCheck, CHECK_INTERVAL_MS);
    return () => {
      observer.disconnect();
      clearInterval(interval);
      clearTimeout(timer);
    };
  }, [enabled, rootRef]);
}
