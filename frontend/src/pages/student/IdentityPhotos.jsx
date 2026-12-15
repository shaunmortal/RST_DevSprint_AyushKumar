import { POSE_PROMPTS, POSES } from "../../proctoring/poseRules.js";
import { FACE_TEXT } from "../../hooks/useIdentityCapture.js";

// The three identity photos: one step per pose, taken by themselves once the pose is held.

const POSE_LABELS = { Centre: "Centre", Left: "Left", Right: "Right" };

function stepText(identity, pose) {
  if (identity.status === "ok") {
    return `${POSE_PROMPTS[pose]}. Hold still...`;
  }
  if (identity.status === "turn" || identity.status === "loading") {
    return `${POSE_PROMPTS[pose]}.`;
  }
  return FACE_TEXT[identity.status];
}

function CurrentStep({ identity }) {
  const { pose } = identity;
  if (!pose) {
    return <p className="small">All three photos are taken. Retake any photo if it is unclear.</p>;
  }
  const number = POSES.indexOf(pose) + 1;
  return (
    <div className="photo-step stack">
      <p aria-live="polite">
        <strong>
          Photo {number} of {POSES.length}:
        </strong>{" "}
        {stepText(identity, pose)}
      </p>
      <progress max={1} value={identity.progress} aria-label={`Photo ${number} progress`} />
      {identity.manualAllowed && (
        <div className="actions">
          <span className="small muted">
            If the photo is not taken automatically, follow the instruction and use Capture.
          </span>
          <button type="button" className="btn btn-sm" onClick={identity.capture}>
            Capture
          </button>
        </div>
      )}
    </div>
  );
}

/** `identity` from useIdentityCapture. */
export function IdentityPhotos({ identity }) {
  return (
    <div className="stack" aria-labelledby="identity-photos">
      <h3 id="identity-photos">Identity photos</h3>
      <CurrentStep identity={identity} />
      <ul className="photo-list">
        {POSES.map((pose) => {
          const photo = identity.photos[pose];
          return (
            <li key={pose} className={pose === identity.pose ? "current" : undefined}>
              {photo ? (
                <img src={photo.url} alt={`Candidate, ${POSE_LABELS[pose]}`} />
              ) : (
                <div className="photo-empty">Not taken</div>
              )}
              <span className="small">{POSE_LABELS[pose]}</span>
              {photo && (
                <button
                  type="button"
                  className="btn btn-sm btn-ghost"
                  onClick={() => identity.retake(pose)}
                  aria-label={`Retake the ${POSE_LABELS[pose]} photo`}
                >
                  Retake
                </button>
              )}
            </li>
          );
        })}
      </ul>
    </div>
  );
}
