// Exam form values, validation (same rules as the API's ExamService) and the request body.

import { fromZonedInputValue, toZonedInputValue } from "../../utils/timeZone.js";

const MINUTE_MS = 60_000;
const HOUR_MS = 60 * MINUTE_MS;
const MAX_TITLE_LENGTH = 200;
const MAX_DESCRIPTION_LENGTH = 2000;
const MAX_DURATION_MINUTES = 1440;
const MAX_PENALTY = 100;

/**
 * A new exam starts in about an hour, stays open for two hours, records the webcam, has no
 * negative marking and shows every student the same order. examinerId stays empty unless an admin
 * picks the examiner the exam is for.
 */
export function emptyExamValues(now = Date.now()) {
  const start = Math.ceil((now + HOUR_MS) / MINUTE_MS) * MINUTE_MS;
  return {
    title: "",
    description: "",
    examinerId: "",
    subjectId: "",
    startAt: toZonedInputValue(new Date(start).toISOString()),
    endAt: toZonedInputValue(new Date(start + 2 * HOUR_MS).toISOString()),
    durationMinutes: "30",
    passingMarks: "",
    wrongAnswerPenalty: "0",
    unansweredPenalty: "0",
    questionIds: [],
    studentIds: [],
    isPublished: false,
    requireCamera: true,
    shuffleQuestions: false,
    shuffleOptions: false,
  };
}

/** Form values from an ExamDetailDto. Students who are no longer active cannot stay assigned. */
export function examValuesFrom(detail, activeStudents) {
  const activeIds = new Set(activeStudents.map((student) => student.id));
  return {
    title: detail.exam.title,
    description: detail.description ?? "",
    examinerId: String(detail.exam.createdById),
    subjectId: String(detail.subjectId),
    startAt: toZonedInputValue(detail.exam.startAtUtc),
    endAt: toZonedInputValue(detail.exam.endAtUtc),
    durationMinutes:
      detail.exam.durationMinutes === null ? "" : String(detail.exam.durationMinutes),
    passingMarks: String(detail.exam.passingMarks),
    wrongAnswerPenalty: String(detail.exam.wrongAnswerPenalty),
    unansweredPenalty: String(detail.exam.unansweredPenalty),
    questionIds: detail.questions.map((question) => question.questionId),
    studentIds: detail.students.map((student) => student.id).filter((id) => activeIds.has(id)),
    isPublished: detail.exam.isPublished,
    requireCamera: detail.exam.requireCamera,
    shuffleQuestions: detail.exam.shuffleQuestions,
    shuffleOptions: detail.exam.shuffleOptions,
  };
}

function isWholeNumber(value) {
  return value.trim() !== "" && Number.isInteger(Number(value));
}

/**
 * Returns { field: message } for every invalid field; empty when the form can be sent.
 * `requireExaminer` is true for an admin creating an exam, who must choose the examiner it is for.
 */
export function validateExam(values, totalMarks, now, requireExaminer = false) {
  const errors = {};
  const title = values.title.trim();
  if (title.length < 3 || title.length > MAX_TITLE_LENGTH) {
    errors.title = "Title must be 3 to 200 characters.";
  }
  if (values.description.length > MAX_DESCRIPTION_LENGTH) {
    errors.description = "Instructions can be at most 2000 characters.";
  }
  if (requireExaminer && !values.examinerId) {
    errors.examinerId = "Choose the examiner who will own this exam.";
  }
  if (!values.subjectId) {
    errors.subjectId = "Choose a subject.";
  }

  // datetime-local values have no offset: they are times in the configured time zone.
  const start = fromZonedInputValue(values.startAt).getTime();
  const end = fromZonedInputValue(values.endAt).getTime();
  if (Number.isNaN(start)) {
    errors.startAt = "Choose a start date and time.";
  }
  if (Number.isNaN(end)) {
    errors.endAt = "Choose an end date and time.";
  } else if (end <= start) {
    errors.endAt = "The end time must be after the start time.";
  } else if (end <= now) {
    errors.endAt = "The end time must be in the future.";
  }

  if (values.durationMinutes.trim() !== "") {
    const minutes = Number(values.durationMinutes);
    if (!isWholeNumber(values.durationMinutes) || minutes < 1 || minutes > MAX_DURATION_MINUTES) {
      errors.durationMinutes = "Duration must be a whole number from 1 to 1440 minutes.";
    } else if (minutes > (end - start) / MINUTE_MS) {
      errors.durationMinutes = "The duration cannot be longer than the time between start and end.";
    }
  }

  if (values.questionIds.length === 0) {
    errors.questionIds = "Select at least one question.";
  }
  if (!isWholeNumber(values.passingMarks) || Number(values.passingMarks) < 0) {
    errors.passingMarks = "Passing marks must be a whole number (0 or more).";
  } else if (Number(values.passingMarks) > totalMarks) {
    errors.passingMarks = `Passing marks cannot be more than the total marks (${totalMarks}).`;
  }
  for (const name of ["wrongAnswerPenalty", "unansweredPenalty"]) {
    const penalty = Number(values[name]);
    if (!isWholeNumber(values[name]) || penalty < 0 || penalty > MAX_PENALTY) {
      errors[name] = "Enter a whole number of marks from 0 to 100.";
    }
  }
  if (values.isPublished && values.studentIds.length === 0) {
    errors.studentIds = "Assign at least one student before publishing.";
  }
  return errors;
}

/** Body for POST /api/exams and PUT /api/exams/{id} (ExamRequest). Times are sent in UTC. */
export function toExamRequest(values) {
  return {
    title: values.title.trim(),
    description: values.description.trim() || null,
    subjectId: Number(values.subjectId),
    questionIds: values.questionIds,
    passingMarks: Number(values.passingMarks),
    wrongAnswerPenalty: Number(values.wrongAnswerPenalty),
    unansweredPenalty: Number(values.unansweredPenalty),
    startAt: fromZonedInputValue(values.startAt).toISOString(),
    endAt: fromZonedInputValue(values.endAt).toISOString(),
    durationMinutes: values.durationMinutes.trim() === "" ? null : Number(values.durationMinutes),
    studentIds: values.studentIds,
    isPublished: values.isPublished,
    requireCamera: values.requireCamera,
    shuffleQuestions: values.shuffleQuestions,
    shuffleOptions: values.shuffleOptions,
    examinerId: values.examinerId === "" ? null : Number(values.examinerId),
  };
}
