import { useEffect, useState } from "react";

import { api } from "../../api/client.js";
import { EmptyState, ErrorAlert, Loading, Modal } from "../../components/ui.jsx";
import { useApi } from "../../hooks/useApi.js";
import { TIME_FORMAT } from "./labels.js";

const BYTES_PER_KB = 1024;
const NO_CLIP = { id: null, url: null, error: null };

/** "10:42:00 – 10:42:30 AM · 512 KB" */
function clipLabel(clip) {
  const from = new Date(clip.recordedFromUtc);
  const to = new Date(clip.recordedToUtc);
  return `${TIME_FORMAT.formatRange(from, to)} · ${Math.ceil(clip.sizeBytes / BYTES_PER_KB)} KB`;
}

/**
 * Downloads one clip and returns { url, error }; url is an object URL, null while loading.
 * Only the chosen clip is kept: its URL is revoked when another clip is picked or the dialog
 * closes, so videos do not pile up in memory.
 */
function useClipUrl(clipId) {
  const [clip, setClip] = useState(NO_CLIP);

  useEffect(() => {
    if (clipId === null) {
      return undefined;
    }
    const controller = new AbortController();
    let url = null;
    api(`/monitoring/camera-clips/${clipId}`, { signal: controller.signal, responseType: "blob" })
      .then((blob) => {
        // After the cleanup nobody would revoke a new URL, so none is created.
        if (!controller.signal.aborted) {
          url = URL.createObjectURL(blob);
          setClip({ id: clipId, url, error: null });
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setClip({ id: clipId, url: null, error });
        }
      });
    return () => {
      controller.abort();
      if (url) {
        URL.revokeObjectURL(url);
      }
      // Picking this clip again must load it anew instead of showing the revoked URL.
      setClip(NO_CLIP);
    };
  }, [clipId]);

  return clip.id === clipId ? clip : NO_CLIP;
}

function ClipPlayer({ video, onEnded }) {
  if (video.error) {
    return <ErrorAlert error={video.error} />;
  }
  if (!video.url) {
    return <Loading label="Loading clip..." />;
  }
  // Starts muted, so the browser allows autoplay; the examiner can turn the sound on.
  return (
    <video
      className="clip-video"
      src={video.url}
      controls
      autoPlay
      muted
      playsInline
      onEnded={onEnded}
    />
  );
}

/** Shown left to right as the candidate faced the camera. */
const PHOTO_ORDER = ["Left", "Centre", "Right"];

/**
 * Downloads the attempt's identity photos and returns { photos: { Centre: url, ... }, error }.
 * The object URLs are revoked when the dialog closes.
 */
function useIdentityPhotoUrls(attemptId, list) {
  const [state, setState] = useState({ photos: {}, error: null });
  const poses = list.map((photo) => photo.pose).join(",");

  useEffect(() => {
    if (!poses) {
      return undefined;
    }
    const controller = new AbortController();
    const urls = [];
    Promise.all(
      poses.split(",").map((pose) =>
        api(`/monitoring/attempts/${attemptId}/identity-photos/${pose}`, {
          signal: controller.signal,
          responseType: "blob",
        }).then((blob) => [pose, blob]),
      ),
    )
      .then((blobs) => {
        if (controller.signal.aborted) {
          return;
        }
        const photos = Object.fromEntries(
          blobs.map(([pose, blob]) => {
            const url = URL.createObjectURL(blob);
            urls.push(url);
            return [pose, url];
          }),
        );
        setState({ photos, error: null });
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setState({ photos: {}, error });
        }
      });
    return () => {
      controller.abort();
      urls.forEach((url) => URL.revokeObjectURL(url));
    };
  }, [attemptId, poses]);

  return state;
}

/** The three photos the candidate took in the pre-exam check, with their capture times. */
function IdentityPhotoStrip({ attemptId }) {
  const list = useApi(`/monitoring/attempts/${attemptId}/identity-photos`);
  const photos = list.data ?? [];
  const images = useIdentityPhotoUrls(attemptId, photos);

  if (list.loading) {
    return <Loading label="Loading identity photos..." />;
  }
  if (list.error || images.error) {
    return <ErrorAlert error={list.error ?? images.error} />;
  }
  if (photos.length === 0) {
    return <p className="muted">No identity photos were taken for this attempt.</p>;
  }
  return (
    <section aria-labelledby="identity-photos-title">
      <h3 id="identity-photos-title">Identity photos</h3>
      <ul className="identity-photos">
        {PHOTO_ORDER.map((pose) => {
          const photo = photos.find((item) => item.pose === pose);
          return (
            <li key={pose}>
              {images.photos[pose] ? (
                <img src={images.photos[pose]} alt={`${pose} view of the candidate`} />
              ) : (
                <div className="identity-photo-missing">{photo ? "Loading..." : "Not taken"}</div>
              )}
              <span className="small">
                {pose}
                {photo && ` · ${TIME_FORMAT.format(new Date(photo.capturedAtUtc))}`}
              </span>
            </li>
          );
        })}
      </ul>
    </section>
  );
}

/** Webcam clips of one attempt. Opens on the newest clip; each clip plays on into the next one. */
export default function CameraClipsModal({ attemptId, studentName, onClose }) {
  const clips = useApi(`/monitoring/attempts/${attemptId}/camera-clips`);
  const [selectedId, setSelectedId] = useState(null);
  const list = clips.data ?? [];
  // The API lists clips oldest first.
  const activeId = selectedId ?? list.at(-1)?.id ?? null;
  const video = useClipUrl(activeId);

  function playNext() {
    const next = list[list.findIndex((clip) => clip.id === activeId) + 1];
    if (next) {
      setSelectedId(next.id);
    }
  }

  function renderBody() {
    if (clips.loading) {
      return <Loading />;
    }
    if (clips.error) {
      return <ErrorAlert error={clips.error} />;
    }
    if (list.length === 0) {
      return (
        <EmptyState title="No camera clips">
          None were uploaded yet, or they were deleted because the exam ended a while ago.
        </EmptyState>
      );
    }
    return (
      <div className="stack">
        <h3>Camera clips</h3>
        <div className="field">
          <label htmlFor="camera-clip">Clip ({list.length} recorded)</label>
          <select
            id="camera-clip"
            value={activeId}
            onChange={(event) => setSelectedId(Number(event.target.value))}
          >
            {list.map((clip) => (
              <option key={clip.id} value={clip.id}>
                {clipLabel(clip)}
              </option>
            ))}
          </select>
        </div>
        <ClipPlayer video={video} onEnded={playNext} />
      </div>
    );
  }

  return (
    <Modal open title={`Camera clips · ${studentName}`} onClose={onClose}>
      <div className="stack">
        <IdentityPhotoStrip attemptId={attemptId} />
        {renderBody()}
      </div>
    </Modal>
  );
}
