import { useEffect, useRef } from "react";

// Let React finish its own updates first (a dialog opens in an effect, after the render).
const CHECK_DELAY_MS = 400;
const MIN_WATERMARK_OPACITY = 0.05;

function isShown(element, minOpacity = 0.01) {
  if (!element?.isConnected) {
    return false;
  }
  const style = getComputedStyle(element);
  return (
    style.display !== "none" && style.visibility !== "hidden" && Number(style.opacity) >= minOpacity
  );
}

/** What was changed outside the app, or null when the page is as the app rendered it. */
function findTampering(root, locked) {
  if (!root.isConnected) {
    return "The exam page was removed.";
  }
  if (!isShown(root.querySelector(".watermark"), MIN_WATERMARK_OPACITY)) {
    return "The identity watermark was removed or hidden.";
  }
  const lock = root.querySelector("dialog.paper-lock");
  if (locked && !(lock?.open && isShown(lock))) {
    return "The paper lock was removed or hidden while the paper was locked.";
  }
  return null;
}

/**
 * Detects a "tampered paper": the exam page changed outside the app, for example in DevTools or
 * by an extension, to remove the watermark or to read the questions through the paper lock.
 * Checks run shortly after any change to the page. onTamper(reason) runs at most once.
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
    const observer = new MutationObserver(() => {
      clearTimeout(timer);
      timer = setTimeout(check, CHECK_DELAY_MS);
    });
    observer.observe(document.body, {
      subtree: true,
      childList: true,
      attributes: true,
      attributeFilter: ["style", "class", "open", "hidden"],
    });
    return () => {
      observer.disconnect();
      clearTimeout(timer);
    };
  }, [enabled, rootRef]);
}
