// Face and phone detection with MediaPipe, entirely in the browser: the WASM runtime and the two
// models are downloaded when an exam needs them, and the camera frames are analysed on the device.
// MediaPipe itself is imported on demand, so pages without the camera never download it.

import { dependencies } from "../../package.json";

// The WASM runtime must be the same build as the JavaScript API, hence the exact version pin.
// 0.10.35 rather than 1.x: from 1.0.0 on, MediaPipe also sends usage metrics to Google.
const WASM_URL = `https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@${dependencies["@mediapipe/tasks-vision"]}/wasm`;
const FACE_MODEL_URL =
  "https://storage.googleapis.com/mediapipe-models/face_detector/blaze_face_short_range/float16/1/blaze_face_short_range.tflite";
const PHONE_MODEL_URL =
  "https://storage.googleapis.com/mediapipe-models/object_detector/efficientdet_lite0/int8/1/efficientdet_lite0.tflite";
const PHONE_LABEL = "cell phone"; // the COCO label EfficientDet uses for phones

/** The best score among detections, 0 when there are none. */
function bestScore(detections) {
  return Math.max(0, ...detections.map((detection) => detection.categories[0]?.score ?? 0));
}

/**
 * Loads the face detector (BlazeFace short range) and the phone detector (EfficientDet-Lite0).
 * Resolves to { detectFaces(video, now), detectPhone(video, now), close() }. Rejects when either
 * cannot be loaded, e.g. offline, blocked by a firewall or no WebAssembly.
 */
export async function loadDetectors() {
  const { FaceDetector, FilesetResolver, ObjectDetector } = await import("@mediapipe/tasks-vision");
  const vision = await FilesetResolver.forVisionTasks(WASM_URL);
  // One after the other: each task loads the WASM loader script through the same global.
  const faceDetector = await FaceDetector.createFromOptions(vision, {
    baseOptions: { modelAssetPath: FACE_MODEL_URL },
    runningMode: "VIDEO",
  });
  const phoneDetector = await ObjectDetector.createFromOptions(vision, {
    baseOptions: { modelAssetPath: PHONE_MODEL_URL },
    runningMode: "VIDEO",
    categoryAllowlist: [PHONE_LABEL],
    maxResults: 1,
  }).catch((error) => {
    faceDetector.close();
    throw error;
  });

  return {
    /** Faces in the current frame as { score, keypoints } with the keypoints in pixels. */
    detectFaces(video, now) {
      const { videoWidth, videoHeight } = video;
      return faceDetector.detectForVideo(video, now).detections.map((detection) => ({
        score: bestScore([detection]),
        keypoints: detection.keypoints.map(({ x, y }) => ({
          x: x * videoWidth,
          y: y * videoHeight,
        })),
      }));
    },
    /** The best phone score in the current frame, 0 when no phone is seen. */
    detectPhone(video, now) {
      return bestScore(phoneDetector.detectForVideo(video, now).detections);
    },
    close() {
      faceDetector.close();
      phoneDetector.close();
    },
  };
}
