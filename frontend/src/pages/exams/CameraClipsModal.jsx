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
  // Clips are recorded without sound: muted needs no captions and is always allowed to autoplay.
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
      return <EmptyState title="No clips uploaded yet" />;
    }
    return (
      <div className="stack">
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
      {renderBody()}
    </Modal>
  );
}
