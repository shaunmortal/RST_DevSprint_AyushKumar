import { download } from "../../api/client.js";
import { useAction } from "./helpers.js";

/** Downloads a file from the API (with the login token); shows the error next to the button. */
export function DownloadButton({ path, className = "btn", children }) {
  const { run, busy, error } = useAction();

  return (
    <span className="download">
      <button
        type="button"
        className={className}
        disabled={busy}
        onClick={() => run(() => download(path))}
      >
        {busy ? "Downloading..." : children}
      </button>
      {error && (
        <span className="field-error" role="alert">
          {error.message}
        </span>
      )}
    </span>
  );
}
