import { useState } from "react";

import { api } from "../api/client.js";
import { useAuth } from "../auth/authContext.js";
import {
  Badge,
  EmptyState,
  ErrorAlert,
  Loading,
  PageHeader,
  Pagination,
} from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { usePagedApi } from "../hooks/usePagedApi.js";
import { countLabel } from "../utils/format.js";
import { QuestionFormModal } from "./admin/QuestionFormModal.jsx";
import { CsvImportModal } from "./admin/CsvImportModal.jsx";
import { ConfirmModal } from "./admin/forms.jsx";
import { DIFFICULTIES, OPTION_LETTERS } from "./admin/helpers.js";
import { DIFFICULTY_TONES } from "./exams/labels.js";
import "./QuestionsPage.css";

function QuestionRow({ question, canEdit, onEdit, onDelete }) {
  return (
    <tr>
      <td>
        <div className="bank-text">{question.text}</div>
        <ol className="bank-options">
          {question.options.map((option, index) => (
            <li key={option.id} className={option.isCorrect ? "bank-correct" : undefined}>
              <span className="bank-letter">{OPTION_LETTERS[index]}.</span> {option.text}
              {option.isCorrect && <Badge tone="success">Correct</Badge>}
            </li>
          ))}
        </ol>
      </td>
      <td>{question.subjectName}</td>
      <td>
        <Badge tone={DIFFICULTY_TONES[question.difficulty]}>{question.difficulty}</Badge>
      </td>
      <td className="num">{question.marks}</td>
      {canEdit && (
        <td>
          <button type="button" className="btn btn-sm" onClick={onEdit}>
            Edit
          </button>{" "}
          <button type="button" className="btn btn-sm btn-danger" onClick={onDelete}>
            Delete
          </button>
        </td>
      )}
    </tr>
  );
}

function Filters({ subjects, filters, onChange, onSearch }) {
  const [searchInput, setSearchInput] = useState(filters.search);

  function handleSubmit(event) {
    event.preventDefault();
    onSearch(searchInput.trim());
  }

  return (
    <form className="toolbar" onSubmit={handleSubmit}>
      <div className="field">
        <label htmlFor="questions-subject">Subject</label>
        <select
          id="questions-subject"
          value={filters.subjectId}
          onChange={(event) => onChange("subjectId", event.target.value)}
        >
          <option value="">All subjects</option>
          {subjects.map((subject) => (
            <option key={subject.id} value={subject.id}>
              {subject.name}
            </option>
          ))}
        </select>
      </div>
      <div className="field">
        <label htmlFor="questions-difficulty">Difficulty</label>
        <select
          id="questions-difficulty"
          value={filters.difficulty}
          onChange={(event) => onChange("difficulty", event.target.value)}
        >
          <option value="">Any difficulty</option>
          {DIFFICULTIES.map((difficulty) => (
            <option key={difficulty} value={difficulty}>
              {difficulty}
            </option>
          ))}
        </select>
      </div>
      <div className="field">
        <label htmlFor="questions-search">Search</label>
        <input
          id="questions-search"
          type="search"
          placeholder="Question text"
          value={searchInput}
          onChange={(event) => setSearchInput(event.target.value)}
        />
      </div>
      <button type="submit" className="btn">
        Search
      </button>
    </form>
  );
}

export default function QuestionsPage() {
  const { user } = useAuth();
  // Examiners manage their own questions; admins get a read-only view of every question.
  const canEdit = user.role === "Examiner";
  const [filters, setFilters] = useState({ subjectId: "", difficulty: "", search: "" });
  // null = closed, { mode: "form", question } = create (question null) or edit, { mode: "delete", question },
  // { mode: "import" } = CSV import
  const [dialog, setDialog] = useState(null);
  const [notice, setNotice] = useState(null);
  const subjects = useApi("/subjects");
  const {
    data: questions,
    total,
    error,
    loading,
    reload,
    pagination,
  } = usePagedApi("/questions", filters);

  const close = () => setDialog(null);
  const setFilter = (name, value) => setFilters((current) => ({ ...current, [name]: value }));
  function handleSaved() {
    // New and imported questions are first in the list. An edit or a delete stays on its page.
    if (!dialog.question) {
      pagination.onChange(1);
    }
    setDialog(null);
    reload();
  }
  function handleImported(message) {
    setNotice(message);
    handleSaved();
  }

  return (
    <>
      <PageHeader
        title={canEdit ? "Question bank" : "Questions"}
        subtitle={
          canEdit
            ? "Your multiple-choice questions. Each has four options and one correct answer."
            : "Read-only view of every examiner's questions."
        }
      >
        {canEdit && (
          <>
            <button type="button" className="btn" onClick={() => setDialog({ mode: "import" })}>
              Import from CSV
            </button>
            <button
              type="button"
              className="btn btn-primary"
              onClick={() => setDialog({ mode: "form", question: null })}
            >
              New question
            </button>
          </>
        )}
      </PageHeader>

      <div aria-live="polite">{notice && <p className="alert alert-success">{notice}</p>}</div>

      <Filters
        subjects={subjects.data ?? []}
        filters={filters}
        onChange={setFilter}
        onSearch={(search) => setFilter("search", search)}
      />

      <ErrorAlert error={error || subjects.error} />
      {loading && <Loading />}
      {questions && questions.length === 0 && (
        <EmptyState title="No questions found">
          {canEdit ? "Add a question or change the filters." : "Try different filters."}
        </EmptyState>
      )}
      {questions && questions.length > 0 && (
        <>
          <p className="muted small">{countLabel(total, "question")}</p>
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">Question and options</th>
                  <th scope="col">Subject</th>
                  <th scope="col">Difficulty</th>
                  <th scope="col" className="num">
                    Marks
                  </th>
                  {canEdit && <th scope="col">Actions</th>}
                </tr>
              </thead>
              <tbody>
                {questions.map((question) => (
                  <QuestionRow
                    key={question.id}
                    question={question}
                    canEdit={canEdit}
                    onEdit={() => setDialog({ mode: "form", question })}
                    onDelete={() => setDialog({ mode: "delete", question })}
                  />
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
      <Pagination {...pagination} label="Pages of the question list" />

      {dialog?.mode === "form" && (
        <QuestionFormModal
          question={dialog.question}
          subjects={subjects.data ?? []}
          defaultSubjectId={filters.subjectId}
          onClose={close}
          onSaved={handleSaved}
        />
      )}
      {dialog?.mode === "import" && (
        <CsvImportModal
          path="/questions/import"
          item="question"
          maxRows={500}
          onClose={close}
          onImported={handleImported}
        >
          One question per row, below the column headings of the template. Subjects must already
          exist; the correct option is a letter from A to D.
        </CsvImportModal>
      )}
      {dialog?.mode === "delete" && (
        <ConfirmModal
          title="Delete question"
          onClose={close}
          onConfirm={async () => {
            await api(`/questions/${dialog.question.id}`, { method: "DELETE" });
            handleSaved();
          }}
        >
          <p>Delete this question? A question that is used in an exam cannot be deleted.</p>
          <p className="muted">{dialog.question.text}</p>
        </ConfirmModal>
      )}
    </>
  );
}
