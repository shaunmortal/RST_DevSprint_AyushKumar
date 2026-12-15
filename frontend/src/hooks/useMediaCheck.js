import { useCallback, useEffect, useRef, useState } from "react";

import { failureStatus, MEDIA_SUPPORTED, openMedia } from "./mediaDevices.js";

// The camera and microphone for a camera exam, opened as soon as the pre-exam screen appears: the
// browser's own permission prompt is the only prompt. The same stream is then recorded during the
// exam, so the camera is never switched off between the check and the paper.

/** A failed check runs again by itself after this long, e.g. once access was allowed. */
const RECHECK_MS = 10_000;

/** What the candidate can do, by status. */
export const MEDIA_HELP = {
  starting: "Allow the camera and the microphone when the browser asks.",
  blocked:
    "Camera or microphone access is blocked. Allow both for this site (camera icon in the address bar, or the browser's site settings). The check runs again by itself.",
  missing: "No camera or no microphone was found. Connect both; the check runs again by itself.",
  failed:
    "The camera or the microphone could not be started. Close other apps that use them, such as video calls; the check runs again by itself.",
  stopped:
    "The camera or the microphone stopped. Check the cable or the device; the check runs again by itself.",
  unsupported: "This browser cannot record. Use a recent Chrome, Edge or Firefox.",
};

const STARTING = { status: "starting", stream: null };

/**
 * Opens the camera and the microphone while `enabled`. Returns { status, stream, retry, release }:
 * status is "starting", "on", or a MEDIA_HELP key; release() turns both off, e.g. after the exam.
 * The stream is also turned off when the page is left.
 */
export function useMediaCheck(enabled) {
  const [media, setMedia] = useState(STARTING);
  const streamRef = useRef(null);
  const requestRef = useRef(null); // the latest open; an older answer is thrown away

  const release = useCallback(() => {
    requestRef.current = null;
    streamRef.current?.getTracks().forEach((track) => track.stop());
    streamRef.current = null;
  }, []);

  const begin = useCallback(() => {
    const request = {};
    requestRef.current = request;
    openMedia().then(({ stream, error }) => {
      if (requestRef.current !== request) {
        stream?.getTracks().forEach((track) => track.stop()); // left, or a newer check won
        return;
      }
      if (error) {
        setMedia({ status: failureStatus(error), stream: null });
        return;
      }
      streamRef.current = stream;
      // A device unplugged, or a permission revoked, during the check.
      stream.getTracks().forEach((track) =>
        track.addEventListener("ended", () => {
          if (streamRef.current === stream && requestRef.current === request) {
            release();
            setMedia({ status: "stopped", stream: null });
          }
        }),
      );
      setMedia({ status: "on", stream });
    });
  }, [release]);

  const retry = useCallback(() => {
    setMedia(STARTING);
    begin();
  }, [begin]);

  useEffect(() => {
    if (!enabled || !MEDIA_SUPPORTED) {
      return undefined;
    }
    begin();
    return () => {
      requestRef.current = null;
    };
  }, [enabled, begin]);

  useEffect(() => release, [release]);

  const failed = enabled && media.status !== "on" && media.status !== "starting";
  useEffect(() => {
    if (!failed || !MEDIA_SUPPORTED) {
      return undefined;
    }
    const timer = setTimeout(retry, RECHECK_MS);
    return () => clearTimeout(timer);
  }, [failed, retry]);

  if (!MEDIA_SUPPORTED) {
    return { status: "unsupported", stream: null, retry, release };
  }
  return { ...media, retry, release };
}
