import { useState } from "react";

import { api } from "../../api/client.js";
import { DownloadButton } from "./DownloadButton.jsx";
import { Field, FormModal } from "./forms.jsx";
import { useAction } from "./helpers.js";

// Mirrors MaxImportBytes in backend/Controllers/QuestionsController.cs.
const MAX_FILE_BYTES = 1024 * 1024;

function fileError(file) {
  if (!file) {
    return "Choose a CSV file.";
  }
  if (!file.name.toLowerCase().endsWith(".csv")) {
    return "Only .csv files can be imported.";
  }
  return file.size > MAX_FILE_BYTES ? "The file must be at most 1 MB." : undefined;
}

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

/** Uploads a CSV file of questions. If any row is invalid nothing is imported and the problems are listed. */
export function QuestionImportModal({ onClose, onImported }) {
  const [file, setFile] = useState(null);
  const [fileProblem, setFileProblem] = useState();
  const { run, busy, error } = useAction();
  const rowErrors = error?.problem?.rowErrors ?? [];

  function handleSubmit() {
    const problem = fileError(file);
    setFileProblem(problem);
    if (problem) {
      return;
    }
    const body = new FormData();
    body.append("file", file);
    run(async () => {
      const result = await api("/questions/import", { method: "POST", body });
      onImported(result.importedCount);
    });
  }

  return (
    <FormModal
      formId="question-import-form"
      title="Import questions from CSV"
      error={error}
      busy={busy}
      submitLabel="Import"
      onSubmit={handleSubmit}
      onClose={onClose}
    >
      <p className="muted">
        One question per row, below the column headings of the template. Subjects must already
        exist; the correct option is a letter from A to D. In Excel, save the file as &quot;CSV
        UTF-8&quot;. If any row has a problem, no questions are imported.
      </p>
      <div>
        <DownloadButton path="/questions/import/template" className="btn btn-sm">
          Download template
        </DownloadButton>
      </div>
      <Field
        id="question-import-file"
        label="CSV file"
        error={fileProblem}
        hint="At most 1 MB and 500 questions."
      >
        {(props) => (
          <input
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
