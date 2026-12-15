import { useCallback, useEffect, useRef, useState } from "react";

import { loadDetectors } from "../proctoring/faceDetectors.js";
import {
  holdPose,
  INITIAL_HOLD,
  isFrameClear,
  MANUAL_CAPTURE_AFTER_MS,
  POSES,
} from "../proctoring/poseRules.js";

// The face part of the pre-exam check and the three identity photos (centre, left, right). Faces
// are found on this device with the same detector the exam uses; a photo is taken by itself once
// exactly one face has held the asked pose for a moment. Only the three photos are uploaded.

const SAMPLE_MS = 200;
const PHOTO_WIDTH = 320;
const PHOTO_HEIGHT = 240;
const PHOTO_QUALITIES = [0.8, 0.6]; // the second only if the first is over the size limit
const MAX_PHOTO_BYTES = 150 * 1024; // the server's limit per photo
const LIGHT_WIDTH = 32;
const LIGHT_HEIGHT = 24;

/** A JPEG of the current frame, or null if none fits the size limit. */
async function takePhoto(video) {
  const canvas = document.createElement("canvas");
  canvas.width = PHOTO_WIDTH;
  canvas.height = PHOTO_HEIGHT;
  canvas.getContext("2d").drawImage(video, 0, 0, PHOTO_WIDTH, PHOTO_HEIGHT);
  for (const quality of PHOTO_QUALITIES) {
    const blob = await new Promise((resolve) => canvas.toBlob(resolve, "image/jpeg", quality));
    if (blob && blob.size <= MAX_PHOTO_BYTES) {
      return blob;
    }
  }
  return null;
}

/** Whether the frame has enough light and detail, from a tiny copy of it. */
function frameIsClear(video, canvas) {
  const context = canvas.getContext("2d", { willReadFrequently: true });
  context.drawImage(video, 0, 0, LIGHT_WIDTH, LIGHT_HEIGHT);
  return isFrameClear(context.getImageData(0, 0, LIGHT_WIDTH, LIGHT_HEIGHT).data);
}

/** What the candidate is told about the camera picture, by status. */
export const FACE_TEXT = {
  loading: "Starting face detection...",
  off: "Face detection is not available on this device. Take the photos with the Capture button.",
  dark: "Your face is not clearly visible. Uncover the camera or improve the lighting.",
  noFace: "No face is visible. Only the candidate may be visible in the camera.",
  manyFaces: "More than one face is visible. Only the candidate may be visible in the camera.",
  turn: "One face is visible.",
  ok: "One face is visible.",
};

const LOADING = { status: "loading", progress: 0, manualAllowed: false };

/**
 * Watches `stream` for faces. With `photosNeeded`, guides the candidate through POSES and takes a
 * photo of each. Returns { status, progress, manualAllowed, pose, photos, capture, retake }:
 * status is "loading", "off" (no detector on this device) or a poseStatus() value; pose is the
 * photo being taken (null when all are done); photos maps each pose to { blob, url }.
 */
export function useIdentityCapture({ stream, photosNeeded }) {
  const [check, setCheck] = useState(LOADING);
  const [photos, setPhotos] = useState({});
  const videoRef = useRef(null);
  const photosRef = useRef(photos);
  const pose = photosNeeded ? (POSES.find((name) => !photos[name]) ?? null) : null;
  const poseRef = useRef(pose);
  const busyRef = useRef(false);

  useEffect(() => {
    photosRef.current = photos;
    poseRef.current = pose;
  }, [photos, pose]);

  // Photo URLs are released when the page is left.
  useEffect(
    () => () => Object.values(photosRef.current).forEach((photo) => URL.revokeObjectURL(photo.url)),
    [],
  );

  const capture = useCallback(async () => {
    const current = poseRef.current;
    const video = videoRef.current;
    if (!current || busyRef.current || !video) {
      return;
    }
    busyRef.current = true;
    const blob = await takePhoto(video);
    busyRef.current = false;
    if (blob && poseRef.current === current) {
      setPhotos((taken) => ({ ...taken, [current]: { blob, url: URL.createObjectURL(blob) } }));
    }
  }, []);

  const retake = useCallback((name) => {
    setPhotos((taken) => {
      if (taken[name]) {
        URL.revokeObjectURL(taken[name].url);
      }
      const { [name]: _removed, ...rest } = taken;
      return rest;
    });
  }, []);

  useEffect(() => {
    if (!stream) {
      return undefined;
    }
    const video = document.createElement("video"); // never shown: it feeds frames to the detector
    video.muted = true;
    video.playsInline = true;
    video.srcObject = stream;
    video.play().catch(() => {});
    videoRef.current = video;
    const lightCanvas = Object.assign(document.createElement("canvas"), {
      width: LIGHT_WIDTH,
      height: LIGHT_HEIGHT,
    });
    let detectors = null;
    let timer = null;
    let running = true;
    let hold = INITIAL_HOLD;
    let holdingPose = null;
    let poseSince = performance.now();

    function sample() {
      if (video.readyState < HTMLMediaElement.HAVE_CURRENT_DATA) {
        return;
      }
      const now = performance.now();
      const current = poseRef.current;
      if (current !== holdingPose) {
        holdingPose = current;
        hold = INITIAL_HOLD;
        poseSince = now;
      }
      const seen = {
        faces: detectors.detectFaces(video, now),
        clear: frameIsClear(video, lightCanvas),
      };
      const result = holdPose(hold, seen, current ?? "Centre", now);
      hold = result.hold;
      const oneFace = seen.clear && seen.faces.length === 1;
      setCheck({
        pose: current,
        status: result.status,
        progress: current ? result.progress : 0,
        manualAllowed: Boolean(current) && oneFace && now - poseSince >= MANUAL_CAPTURE_AFTER_MS,
      });
      if (current && result.ready) {
        hold = INITIAL_HOLD;
        capture();
      }
    }

    loadDetectors().then(
      (loaded) => {
        if (!running) {
          loaded.close();
          return;
        }
        detectors = loaded;
        timer = setInterval(() => {
          try {
            sample();
          } catch {
            clearInterval(timer); // e.g. the graphics context was lost: photos by hand from now on
            setCheck({ status: "off", progress: 0, manualAllowed: true });
          }
        }, SAMPLE_MS);
      },
      () => running && setCheck({ status: "off", progress: 0, manualAllowed: true }),
    );
    return () => {
      running = false;
      clearInterval(timer);
      detectors?.close();
      video.pause();
      video.srcObject = null;
      videoRef.current = null;
    };
  }, [stream, capture]);

  // Right after a photo, the last sample still describes the previous pose until the next one.
  const fresh = check.pose === pose || check.status !== "ok";
  return {
    ...check,
    status: fresh ? check.status : "turn",
    progress: fresh ? check.progress : 0,
    pose,
    photos,
    capture,
    retake,
  };
}
