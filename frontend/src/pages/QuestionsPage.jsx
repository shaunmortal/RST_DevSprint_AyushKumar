import { useState } from "react";

import { api } from "../api/client.js";
import { useAuth } from "../auth/authContext.js";
import { Badge, EmptyState, ErrorAlert, Loading, PageHeader } from "../components/ui.jsx";
import { useApi } from "../hooks/useApi.js";
import { QuestionFormModal } from "./admin/QuestionFormModal.jsx";
import { QuestionImportModal } from "./admin/QuestionImportModal.jsx";
import { ConfirmModal } from "./admin/forms.jsx";
import { DIFFICULTIES, OPTION_LETTERS, withQuery } from "./admin/helpers.js";
import "./QuestionsPage.css";

const DIFFICULTY_TONES = { Easy: "success", Medium: "warning", Hard: "danger" };

function QuestionCard({ question, canEdit, onEdit, onDelete }) {
  return (
    <article className="card question-card">
      <div className="question-meta">
        <Badge tone="info">{question.subjectName}</Badge>
        <Badge tone={DIFFICULTY_TONES[question.difficulty]}>{question.difficulty}</Badge>
        <span className="muted small">
          {question.marks} {question.marks === 1 ? "mark" : "marks"}
        </span>
        <span className="spacer" />
        {canEdit && (
          <div className="actions">
            <button type="button" className="btn btn-sm" onClick={onEdit}>
              Edit
            </button>
            <button type="button" className="btn btn-sm btn-danger" onClick={onDelete}>
              Delete
            </button>
          </div>
        )}
      </div>
      <p className="question-text">{question.text}</p>
      <ol className="option-list">
        {question.options.map((option, index) => (
          <li key={option.id} className={option.isCorrect ? "option option-correct" : "option"}>
            <span className="option-letter">{OPTION_LETTERS[index]}</span>
            <span className="option-text">{option.text}</span>
            {option.isCorrect && <Badge tone="success">Correct</Badge>}
          </li>
        ))}
      </ol>
    </article>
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
  const { data: questions, error, loading, reload } = useApi(withQuery("/questions", filters));

  const close = () => setDialog(null);
  const setFilter = (name, value) => setFilters((current) => ({ ...current, [name]: value }));
  function handleSaved() {
    setDialog(null);
    reload();
  }
  function handleImported(count) {
    setNotice(`Imported ${count} ${count === 1 ? "question" : "questions"}.`);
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
        <div className="stack">
          <p className="muted small">
            {questions.length} {questions.length === 1 ? "question" : "questions"}
          </p>
          {questions.map((question) => (
            <QuestionCard
              key={question.id}
              question={question}
              canEdit={canEdit}
              onEdit={() => setDialog({ mode: "form", question })}
              onDelete={() => setDialog({ mode: "delete", question })}
            />
          ))}
        </div>
      )}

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
        <QuestionImportModal onClose={close} onImported={handleImported} />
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
