import { useState } from "react";

import { api } from "../../api/client.js";
import { countLabel } from "../../utils/format.js";
import { DownloadButton } from "./DownloadButton.jsx";
import { csvFileError } from "./csvFile.js";
import { Field, FormModal } from "./forms.jsx";
import { useAction } from "./helpers.js";

/** The problems the server found, by line of the file. */
function RowErrors({ rowErrors }) {
  return (
    <div className="table-wrap import-errors">
      <table className="table">
        <thead>
          <tr>
            <th scope="col" className="num">
              Line
            </th>
            <th scope="col">Problem</th>
          </tr>
        </thead>
        <tbody>
          {rowErrors.map((rowError) => (
            <tr key={`${rowError.line}-${rowError.message}`}>
              <td className="num">{rowError.line}</td>
              <td>{rowError.message}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/**
 * Uploads a CSV file to `path`, e.g. "/questions/import"; its empty template is served below that path. `item` is
 * what one row holds, e.g. "question", and `children` explains the columns. If any row is invalid nothing is
 * imported and the problems are listed; otherwise `onImported` gets the message to show.
 */
export function CsvImportModal({ path, item, maxRows, onClose, onImported, children }) {
  const [file, setFile] = useState(null);
  const [fileProblem, setFileProblem] = useState();
  const [failures, setFailures] = useState(0);
  const { run, busy, error } = useAction();
  const rowErrors = error?.problem?.rowErrors ?? [];

  async function handleSubmit() {
    const problem = csvFileError(file);
    setFileProblem(problem);
    if (problem) {
      return;
    }
    const body = new FormData();
    body.append("file", file);
    const imported = await run(async () => {
      const result = await api(path, { method: "POST", body });
      onImported(`Imported ${countLabel(result.importedCount, item)}.`);
    });
    if (!imported) {
      // Empties the file input, so the corrected file is chosen again: a browser cannot read a file
      // that was changed after it was chosen.
      setFile(null);
      setFailures((count) => count + 1);
    }
  }

  return (
    <FormModal
      formId="csv-import-form"
      title={`Import ${item}s from CSV`}
      error={error}
      busy={busy}
      submitLabel="Import"
      onSubmit={handleSubmit}
      onClose={onClose}
    >
      <p className="muted">
        {children} In Excel, save the file as &quot;CSV UTF-8&quot;. If any row has a problem,
        nothing is imported.
      </p>
      <div>
        <DownloadButton path={`${path}/template`} className="btn btn-sm">
          Download template
        </DownloadButton>
      </div>
      <Field
        id="csv-import-file"
        label="CSV file"
        error={fileProblem}
        hint={`At most 1 MB and ${countLabel(maxRows, item)}.`}
      >
        {(props) => (
          <input
            key={failures}
            {...props}
            type="file"
            accept=".csv,text/csv"
            onChange={(event) => setFile(event.target.files[0] ?? null)}
          />
        )}
      </Field>
      {rowErrors.length > 0 && <RowErrors rowErrors={rowErrors} />}
    </FormModal>
  );
}
