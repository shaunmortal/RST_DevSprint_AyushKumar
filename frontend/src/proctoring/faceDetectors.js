// Face and phone detection with MediaPipe, entirely in the browser: the WASM runtime and the two
// models are downloaded when an exam needs them, and the camera frames are analysed on the device.
// MediaPipe itself is imported on demand, so pages without the camera never download it.
//
// The WASM runtime is served by this app from the installed package rather than a CDN, so it is
// the exact build the JavaScript API expects and no third-party server can swap it. The models are
// not in the package and come from Google's model storage. The package stays on 0.10.35: from
// 1.0.0 on, MediaPipe also sends usage metrics to Google.

import noSimdLoaderUrl from "@mediapipe/tasks-vision/vision_wasm_nosimd_internal.js?url";
import noSimdBinaryUrl from "@mediapipe/tasks-vision/vision_wasm_nosimd_internal.wasm?url";
import simdLoaderUrl from "@mediapipe/tasks-vision/vision_wasm_internal.js?url";
import simdBinaryUrl from "@mediapipe/tasks-vision/vision_wasm_internal.wasm?url";

const FACE_MODEL_URL =
  "https://storage.googleapis.com/mediapipe-models/face_detector/blaze_face_short_range/float16/1/blaze_face_short_range.tflite";
const PHONE_MODEL_URL =
  "https://storage.googleapis.com/mediapipe-models/object_detector/efficientdet_lite0/int8/1/efficientdet_lite0.tflite";
const PHONE_LABEL = "cell phone"; // the COCO label EfficientDet uses for phones

/**
 * The current video frame drawn onto `canvas`. The detectors read this copy, not the video: Chrome
 * on macOS was seen handing MediaPipe a blank picture straight from a camera <video>, so no face was
 * ever found, while the same frame copied onto a canvas was read correctly.
 */
function copyFrame(video, canvas) {
  if (canvas.width !== video.videoWidth || canvas.height !== video.videoHeight) {
    canvas.width = video.videoWidth;
    canvas.height = video.videoHeight;
  }
  canvas.getContext("2d").drawImage(video, 0, 0);
  return canvas;
}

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
  // The same choice FilesetResolver.forVisionTasks() makes, with this app's own file URLs.
  const vision = (await FilesetResolver.isSimdSupported())
    ? { wasmLoaderPath: simdLoaderUrl, wasmBinaryPath: simdBinaryUrl }
    : { wasmLoaderPath: noSimdLoaderUrl, wasmBinaryPath: noSimdBinaryUrl };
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

  const frame = document.createElement("canvas");
  return {
    /** Faces in the current frame as { score, keypoints } with the keypoints in pixels. */
    detectFaces(video, now) {
      const { videoWidth, videoHeight } = video;
      return faceDetector
        .detectForVideo(copyFrame(video, frame), now)
        .detections.map((detection) => ({
          score: bestScore([detection]),
          keypoints: detection.keypoints.map(({ x, y }) => ({
            x: x * videoWidth,
            y: y * videoHeight,
          })),
        }));
    },
    /** The best phone score in the current frame, 0 when no phone is seen. */
    detectPhone(video, now) {
      return bestScore(phoneDetector.detectForVideo(copyFrame(video, frame), now).detections);
    },
    close() {
      faceDetector.close();
      phoneDetector.close();
    },
  };
}
