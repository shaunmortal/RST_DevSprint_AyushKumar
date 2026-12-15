// Rules for ticking students in a list. `selectedIds` is an array of user ids and is never changed in place.

/** Ticks every member of a student group (the API returns active ones only) and keeps what was ticked. */
export function addGroupMembers(selectedIds, group) {
  return [...new Set([...selectedIds, ...group.studentIds])];
}

/** The students whose name or email contains the search text; all of them while it is blank. */
export function matchingStudents(students, search) {
  const text = search.trim().toLowerCase();
  return students.filter((student) =>
    `${student.fullName} ${student.email}`.toLowerCase().includes(text),
  );
}

/** "Select all" ticks the shown students, or unticks them when all are ticked. Hidden ticks stay. */
export function toggleShown(shownStudents, selectedIds) {
  const shownIds = shownStudents.map((student) => student.id);
  const hiddenIds = selectedIds.filter((id) => !shownIds.includes(id));
  return shownIds.every((id) => selectedIds.includes(id)) ? hiddenIds : [...hiddenIds, ...shownIds];
}

/**
 * The active students, then those who are assigned to the exam but were deactivated since. The exam keeps
 * them until they are unticked, so they must be in the list.
 */
export function withAssignedStudents(activeStudents, assignedStudents) {
  const activeIds = new Set(activeStudents.map((student) => student.id));
  const deactivated = assignedStudents.filter((student) => !activeIds.has(student.id));
  return [...activeStudents, ...deactivated.map((student) => ({ ...student, deactivated: true }))];
}
