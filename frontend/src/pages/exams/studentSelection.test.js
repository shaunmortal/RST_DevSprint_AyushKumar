import assert from "node:assert/strict";
import { describe, test } from "node:test";

import {
  addGroupMembers,
  matchingStudents,
  toggleShown,
  withAssignedStudents,
} from "./studentSelection.js";

const rahul = { id: 1, fullName: "Rahul Verma", email: "student1@invigilo.test" };
const ananya = { id: 2, fullName: "Ananya Gupta", email: "student2@invigilo.test" };
const neha = { id: 3, fullName: "Neha Singh", email: "neha@invigilo.test" };

describe("adding a student group", () => {
  test("ticks every member and keeps the students who were already ticked", () => {
    assert.deepEqual(addGroupMembers([3], { studentIds: [1, 2] }), [3, 1, 2]);
  });

  test("ticks a student once when they were ticked before or are in two groups", () => {
    const withFirstGroup = addGroupMembers([2], { studentIds: [1, 2] });
    assert.deepEqual(addGroupMembers(withFirstGroup, { studentIds: [1, 3] }), [2, 1, 3]);
  });

  test("changes nothing for a group without active members", () => {
    assert.deepEqual(addGroupMembers([1], { studentIds: [] }), [1]);
  });

  test("leaves the selection it was given as it was", () => {
    const selectedIds = [3];
    addGroupMembers(selectedIds, { studentIds: [1] });
    assert.deepEqual(selectedIds, [3]);
  });
});

describe("searching the student list", () => {
  const students = [rahul, ananya, neha];

  test("finds students by part of their name or email in any letter case", () => {
    assert.deepEqual(matchingStudents(students, "VERMA"), [rahul]);
    assert.deepEqual(matchingStudents(students, " student2@ "), [ananya]);
  });

  test("shows every student while the search is blank", () => {
    assert.deepEqual(matchingStudents(students, "  "), students);
  });

  test("shows nobody when nothing matches", () => {
    assert.deepEqual(matchingStudents(students, "xyz"), []);
  });
});

describe("selecting all shown students", () => {
  test("ticks the shown students and keeps ticks the search hides", () => {
    assert.deepEqual(toggleShown([rahul, ananya], [3, 1]), [3, 1, 2]);
  });

  test("unticks only the shown students when all of them are ticked", () => {
    assert.deepEqual(toggleShown([rahul, ananya], [1, 2, 3]), [3]);
  });
});

describe("listing the students of an exam", () => {
  test("adds assigned students who were deactivated since, marked as such", () => {
    assert.deepEqual(withAssignedStudents([rahul, ananya], [ananya, neha]), [
      rahul,
      ananya,
      { ...neha, deactivated: true },
    ]);
  });

  test("lets an examiner untick everyone, also a deactivated student", () => {
    const listed = withAssignedStudents([rahul], [rahul, neha]);
    assert.deepEqual(toggleShown(listed, [rahul.id, neha.id]), []);
  });
});
