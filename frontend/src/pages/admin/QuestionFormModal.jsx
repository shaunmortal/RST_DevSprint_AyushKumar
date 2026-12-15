import { useState } from "react";
import { Link } from "react-router";

import { api } from "../../api/client.js";
import { Field, FormModal } from "./forms.jsx";
import { DIFFICULTIES, OPTION_LETTERS, hasErrors, lengthError, useAction } from "./helpers.js";

// One message per option: empty, too long, or the same as an earlier option (case-insensitive).
function optionErrors(options) {
  const trimmed = options.map((option) => option.trim().toLowerCase());
  return trimmed.map((option, index) => {
    const letter = OPTION_LETTERS[index];
    if (!option) {
      return `Option ${letter} is required.`;
    }
    if (option.length > 500) {
      return `Option ${letter} must be at most 500 characters.`;
    }
    const firstIndex = trimmed.indexOf(option);
    return firstIndex === index
      ? undefined
      : `Option ${letter} is the same as option ${OPTION_LETTERS[firstIndex]}.`;
  });
}

// Mirrors QuestionRequest in backend/Dtos/QuestionBankDtos.cs and the checks in QuestionService.
function validate(values) {
  const marks = Number(values.marks);
  return {
    subjectId: values.subjectId ? undefined : "Choose a subject.",
    text: lengthError("Question text", values.text, 5, 2000),
    marks:
      Number.isInteger(marks) && marks >= 1 && marks <= 100
        ? undefined
        : "Marks must be a whole number from 1 to 100.",
    difficulty: DIFFICULTIES.includes(values.difficulty) ? undefined : "Choose a difficulty.",
    options: optionErrors(values.options),
    correct: values.correctOptionIndex === null ? "Choose the correct option." : undefined,
  };
}

function initialValues(question, defaultSubjectId) {
  if (!question) {
    return {
      subjectId: defaultSubjectId,
      text: "",
      marks: "1",
      difficulty: "Medium",
      options: ["", "", "", ""],
      correctOptionIndex: null,
    };
  }
  return {
    subjectId: String(question.subjectId),
    text: question.text,
    marks: String(question.marks),
    difficulty: question.difficulty,
    options: question.options.map((option) => option.text),
    correctOptionIndex: question.options.findIndex((option) => option.isCorrect),
  };
}

/** Creates an MCQ (`question` = null) or edits one: 4 options, exactly one correct. */
export function QuestionFormModal({ question, subjects, defaultSubjectId, onClose, onSaved }) {
  const [values, setValues] = useState(() => initialValues(question, defaultSubjectId));
  const [errors, setErrors] = useState({});
  const { run, busy, error } = useAction();

  const update = (field) => (event) =>
    setValues((current) => ({ ...current, [field]: event.target.value }));
  const updateOption = (index, text) =>
    setValues((current) => ({
      ...current,
      options: current.options.map((option, i) => (i === index ? text : option)),
    }));

  function handleSubmit() {
    const found = validate(values);
    setErrors(found);
    if (hasErrors(found)) {
      return;
    }

    const body = {
      subjectId: Number(values.subjectId),
      text: values.text.trim(),
      marks: Number(values.marks),
      difficulty: values.difficulty,
      options: values.options.map((option) => option.trim()),
      correctOptionIndex: values.correctOptionIndex,
    };
    run(async () => {
      if (question) {
        await api(`/questions/${question.id}`, { method: "PUT", body });
      } else {
        await api("/questions", { method: "POST", body });
      }
      onSaved();
    });
  }

  return (
    <FormModal
      formId="question-form"
      title={question ? "Edit question" : "New question"}
      error={error}
      busy={busy}
      submitLabel={question ? "Save changes" : "Add question"}
      onSubmit={handleSubmit}
      onClose={onClose}
    >
      <Field id="question-subject" label="Subject" error={errors.subjectId}>
        {(control) => (
          <select {...control} value={values.subjectId} onChange={update("subjectId")}>
            <option value="">Choose a subject</option>
            {subjects.map((subject) => (
              <option key={subject.id} value={subject.id}>
                {subject.name}
              </option>
            ))}
          </select>
        )}
      </Field>
      {subjects.length === 0 && (
        <p className="hint">
          There are no subjects yet. <Link to="/subjects">Create a subject</Link> first.
        </p>
      )}
      <Field id="question-text" label="Question" error={errors.text}>
        {(control) => (
          <textarea {...control} value={values.text} onChange={update("text")} maxLength={2000} />
        )}
      </Field>
      <div className="form-grid">
        <Field id="question-marks" label="Marks" error={errors.marks}>
          {(control) => (
            <input
              {...control}
              type="number"
              min={1}
              max={100}
              step={1}
              inputMode="numeric"
              value={values.marks}
              onChange={update("marks")}
            />
          )}
        </Field>
        <Field id="question-difficulty" label="Difficulty" error={errors.difficulty}>
          {(control) => (
            <select {...control} value={values.difficulty} onChange={update("difficulty")}>
              {DIFFICULTIES.map((difficulty) => (
                <option key={difficulty} value={difficulty}>
                  {difficulty}
                </option>
              ))}
            </select>
          )}
        </Field>
      </div>

      <fieldset className="option-fieldset" aria-describedby="question-options-hint">
        <legend className="field-label">Options</legend>
        <span id="question-options-hint" className="hint">
          Write four different options and select the correct one.
        </span>
        {OPTION_LETTERS.map((letter, index) => {
          const optionError = errors.options?.[index];
          const inputId = `question-option-${index}`;
          return (
            <div key={letter} className="option-edit">
              <input
                type="radio"
                name="correct-option"
                checked={values.correctOptionIndex === index}
                onChange={() => setValues((current) => ({ ...current, correctOptionIndex: index }))}
                aria-label={`Option ${letter} is the correct answer`}
              />
              <label htmlFor={inputId} className="option-edit-letter">
                {letter}
              </label>
              <input
                id={inputId}
                value={values.options[index]}
                onChange={(event) => updateOption(index, event.target.value)}
                maxLength={500}
                aria-invalid={Boolean(optionError)}
                aria-describedby={optionError ? `${inputId}-error` : undefined}
              />
              {optionError && (
                <span id={`${inputId}-error`} className="field-error option-edit-error">
                  {optionError}
                </span>
              )}
            </div>
          );
        })}
        {errors.correct && <span className="field-error">{errors.correct}</span>}
      </fieldset>
    </FormModal>
  );
}
