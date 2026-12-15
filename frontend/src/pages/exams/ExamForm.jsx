import { useState } from "react";
import { Link, useNavigate } from "react-router";

import { api } from "../../api/client.js";
import { useAuth } from "../../auth/authContext.js";
import { ErrorAlert } from "../../components/ui.jsx";
import { useApi } from "../../hooks/useApi.js";
import { TIME_ZONE } from "../../utils/timeZone.js";
import { withQuery } from "../admin/helpers.js";
import AddStudentGroup from "./AddStudentGroup.jsx";
import { emptyExamValues, examValuesFrom, toExamRequest, validateExam } from "./examForm.js";
import QuestionPicker from "./QuestionPicker.jsx";
import StudentChecklist from "./StudentChecklist.jsx";

function FieldError({ name, errors }) {
  if (!errors[name]) {
    return null;
  }
  return (
    <span id={`exam-${name}-error`} className="field-error">
      {errors[name]}
    </span>
  );
}

/**
 * Create or edit an exam. `exam` is the ExamDetailDto when editing and null when creating.
 * Questions always come from the exam owner's question bank: an examiner's own, or for an admin
 * the bank of the examiner the exam belongs to (picked from `examiners` when creating).
 * The page renders this with a `key`, so initial values are read from props only once.
 */
export default function ExamForm({ exam, subjects, students, examiners }) {
  const navigate = useNavigate();
  const { user } = useAuth();
  const [values, setValues] = useState(() =>
    exam ? examValuesFrom(exam, students) : emptyExamValues(),
  );
  const [errors, setErrors] = useState({});
  const [error, setError] = useState(null);
  const [saving, setSaving] = useState(false);

  const examId = exam?.exam.id;
  const isOwnBank = user.role === "Examiner";
  const choosesExaminer = !isOwnBank && !examId;
  const ownerName = examId
    ? exam.exam.createdByName
    : examiners.find((examiner) => String(examiner.id) === values.examinerId)?.fullName;
  const bankName = isOwnBank
    ? "your question bank"
    : `${ownerName ?? "the examiner"}'s question bank`;
  const questions = useApi(
    values.subjectId && (isOwnBank || values.examinerId)
      ? withQuery("/questions", { subjectId: values.subjectId, examinerId: values.examinerId })
      : null,
  );

  const marksById = new Map(
    (questions.data ?? []).map((question) => [question.id, question.marks]),
  );
  const totalMarks = values.questionIds.reduce((sum, id) => sum + (marksById.get(id) ?? 0), 0);

  function setField(name, value) {
    setValues((previous) => ({ ...previous, [name]: value }));
  }

  function changeSubject(subjectId) {
    // Questions belong to one subject, so a new subject starts with an empty selection.
    setValues((previous) => ({ ...previous, subjectId, questionIds: [] }));
  }

  function changeExaminer(examinerId) {
    // Questions belong to one examiner's bank, so a new examiner starts with an empty selection.
    setValues((previous) => ({ ...previous, examinerId, questionIds: [] }));
  }

  function questionPrompt() {
    if (choosesExaminer && !values.examinerId) {
      return "Choose an examiner to see their questions.";
    }
    return values.subjectId ? null : "Choose a subject to see its questions.";
  }

  /** id and aria attributes that link an input to its hint and error message. */
  function fieldProps(name, hasHint = false) {
    const describedBy = [hasHint && `exam-${name}-hint`, errors[name] && `exam-${name}-error`]
      .filter(Boolean)
      .join(" ");
    return {
      id: `exam-${name}`,
      "aria-invalid": Boolean(errors[name]),
      "aria-describedby": describedBy || undefined,
    };
  }

  function penaltyField(name, label) {
    return (
      <div className="field">
        <label htmlFor={`exam-${name}`}>{label}</label>
        <input
          {...fieldProps(name)}
          type="number"
          inputMode="numeric"
          min={0}
          max={100}
          step={1}
          value={values[name]}
          onChange={(event) => setField(name, event.target.value)}
        />
        <FieldError name={name} errors={errors} />
      </div>
    );
  }

  async function handleSubmit(event) {
    event.preventDefault();
    const found = validateExam(values, totalMarks, Date.now(), choosesExaminer);
    setErrors(found);
    if (Object.keys(found).length > 0) {
      setError("Please fix the highlighted fields.");
      window.scrollTo({ top: 0, behavior: "smooth" });
      return;
    }

    setSaving(true);
    setError(null);
    try {
      const saved = await api(examId ? `/exams/${examId}` : "/exams", {
        method: examId ? "PUT" : "POST",
        body: toExamRequest(values),
      });
      navigate(`/exams/${saved.exam.id}`);
    } catch (saveError) {
      setError(saveError);
      setSaving(false);
      window.scrollTo({ top: 0, behavior: "smooth" });
    }
  }

  const submitLabel = examId ? "Save changes" : "Create exam";
  return (
    <form className="form" onSubmit={handleSubmit} noValidate>
      <ErrorAlert error={error} />

      <section className="card form">
        <h2>Details</h2>
        <div className="field">
          <label htmlFor="exam-title">Title</label>
          <input
            {...fieldProps("title")}
            value={values.title}
            maxLength={200}
            onChange={(event) => setField("title", event.target.value)}
          />
          <FieldError name="title" errors={errors} />
        </div>
        <div className="field">
          <label htmlFor="exam-description">Instructions for students (optional)</label>
          <textarea
            {...fieldProps("description")}
            value={values.description}
            maxLength={2000}
            onChange={(event) => setField("description", event.target.value)}
          />
          <FieldError name="description" errors={errors} />
        </div>
        {choosesExaminer && (
          <div className="field">
            <label htmlFor="exam-examinerId">Examiner</label>
            <select
              {...fieldProps("examinerId", true)}
              value={values.examinerId}
              onChange={(event) => changeExaminer(event.target.value)}
            >
              <option value="">Choose an examiner</option>
              {examiners.map((examiner) => (
                <option key={examiner.id} value={examiner.id}>
                  {examiner.fullName} ({examiner.email})
                </option>
              ))}
            </select>
            <span id="exam-examinerId-hint" className="hint">
              The exam belongs to this examiner, and its questions come from their question bank.
            </span>
            <FieldError name="examinerId" errors={errors} />
          </div>
        )}
        <div className="field">
          <label htmlFor="exam-subjectId">Subject</label>
          <select
            {...fieldProps("subjectId")}
            value={values.subjectId}
            onChange={(event) => changeSubject(event.target.value)}
          >
            <option value="">Choose a subject</option>
            {subjects.map((subject) => (
              <option key={subject.id} value={subject.id}>
                {subject.name}
              </option>
            ))}
          </select>
          <FieldError name="subjectId" errors={errors} />
        </div>
      </section>

      <section className="card form">
        <h2>Schedule</h2>
        <p className="hint">
          Times are in {TIME_ZONE}. Students can start only between the start and end time, and
          every attempt is submitted automatically by the server when its time is up.
        </p>
        <div className="form-grid">
          <div className="field">
            <label htmlFor="exam-startAt">Starts at</label>
            <input
              {...fieldProps("startAt")}
              type="datetime-local"
              value={values.startAt}
              onChange={(event) => setField("startAt", event.target.value)}
            />
            <FieldError name="startAt" errors={errors} />
          </div>
          <div className="field">
            <label htmlFor="exam-endAt">Ends at</label>
            <input
              {...fieldProps("endAt")}
              type="datetime-local"
              value={values.endAt}
              onChange={(event) => setField("endAt", event.target.value)}
            />
            <FieldError name="endAt" errors={errors} />
          </div>
          <div className="field">
            <label htmlFor="exam-durationMinutes">Duration in minutes (optional)</label>
            <input
              {...fieldProps("durationMinutes", true)}
              type="number"
              inputMode="numeric"
              min={1}
              max={1440}
              step={1}
              value={values.durationMinutes}
              onChange={(event) => setField("durationMinutes", event.target.value)}
            />
            <span id="exam-durationMinutes-hint" className="hint">
              Counted from when each student starts, but never past the end time. Leave empty to
              allow the whole window.
            </span>
            <FieldError name="durationMinutes" errors={errors} />
          </div>
        </div>
      </section>

      <section className="card form">
        <h2>Proctoring</h2>
        <label className="checkbox-item">
          <input
            type="checkbox"
            checked={values.requireCamera}
            onChange={(event) => setField("requireCamera", event.target.checked)}
          />
          <span>
            Record the student's webcam during the exam
            <span className="hint">
              {" "}
              — students must allow the camera before they can see the questions, and you can watch
              the clips in the live monitor.
            </span>
          </span>
        </label>
        <label className="checkbox-item">
          <input
            type="checkbox"
            checked={values.shuffleQuestions}
            onChange={(event) => setField("shuffleQuestions", event.target.checked)}
          />
          <span>
            Shuffle the questions for each student
            <span className="hint">
              {" "}
              — every student gets their own order, which stays the same after a page refresh.
            </span>
          </span>
        </label>
        <label className="checkbox-item">
          <input
            type="checkbox"
            checked={values.shuffleOptions}
            onChange={(event) => setField("shuffleOptions", event.target.checked)}
          />
          <span>
            Shuffle the options of each question
            <span className="hint">
              {" "}
              — option A for one student can be option C for another; marking is not affected.
            </span>
          </span>
        </label>
      </section>

      <section className="card form">
        <div className="card-header">
          <h2>Questions</h2>
          <span className="muted">
            {values.questionIds.length} selected · {totalMarks} marks
          </span>
        </div>
        <fieldset aria-describedby={errors.questionIds ? "exam-questionIds-error" : undefined}>
          <legend className="field-label">
            Tick questions from {bankName} in the order students should see them
          </legend>
          <QuestionPicker
            prompt={questionPrompt()}
            emptyText={
              isOwnBank
                ? "Your question bank has no questions for this subject yet. Add some on the Question bank page first."
                : `${ownerName}'s question bank has no questions for this subject yet.`
            }
            questions={questions}
            selectedIds={values.questionIds}
            onChange={(ids) => setField("questionIds", ids)}
          />
          <FieldError name="questionIds" errors={errors} />
        </fieldset>
        <div className="form-grid">
          <div className="field">
            <label htmlFor="exam-passingMarks">Passing marks</label>
            <input
              {...fieldProps("passingMarks", true)}
              type="number"
              inputMode="numeric"
              min={0}
              max={totalMarks}
              step={1}
              value={values.passingMarks}
              onChange={(event) => setField("passingMarks", event.target.value)}
            />
            <span id="exam-passingMarks-hint" className="hint">
              Out of {totalMarks} total marks (the sum of the selected questions).
            </span>
            <FieldError name="passingMarks" errors={errors} />
          </div>
          {penaltyField("wrongAnswerPenalty", "Marks lost per wrong answer")}
          {penaltyField("unansweredPenalty", "Marks lost per unanswered question")}
        </div>
        <p className="hint">
          Leave both at 0 for no negative marking. The total never goes below 0.
        </p>
      </section>

      <section className="card form">
        <h2>Students and publishing</h2>
        <fieldset aria-describedby={errors.studentIds ? "exam-studentIds-error" : undefined}>
          <legend className="field-label">
            Assigned students ({values.studentIds.length} selected)
          </legend>
          <AddStudentGroup
            selectedIds={values.studentIds}
            onChange={(ids) => setField("studentIds", ids)}
          />
          <StudentChecklist
            students={students}
            selectedIds={values.studentIds}
            onChange={(ids) => setField("studentIds", ids)}
          />
          <FieldError name="studentIds" errors={errors} />
        </fieldset>
        <label className="checkbox-item">
          <input
            type="checkbox"
            checked={values.isPublished}
            onChange={(event) => setField("isPublished", event.target.checked)}
          />
          <span>
            Publish now
            <span className="hint">
              {" "}
              — assigned students can see the exam and start it on time.
            </span>
          </span>
        </label>
      </section>

      <div className="actions">
        <button type="submit" className="btn btn-primary" disabled={saving || questions.loading}>
          {saving ? "Saving..." : submitLabel}
        </button>
        <Link to={examId ? `/exams/${examId}` : "/exams"} className="btn">
          Cancel
        </Link>
      </div>
    </form>
  );
}
