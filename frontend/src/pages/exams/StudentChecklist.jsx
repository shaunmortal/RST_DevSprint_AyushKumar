import { useId, useState } from "react";

import { matchingStudents, toggleShown } from "./studentSelection.js";

/** The list filters while typing, so Enter has nothing to do and must not submit the form around it. */
function ignoreEnter(event) {
  if (event.key === "Enter") {
    event.preventDefault();
  }
}

/** Searchable checkbox list of students with "Select all". `selectedIds` is an array of user ids. */
export default function StudentChecklist({ students, selectedIds, onChange }) {
  const searchId = useId();
  const [search, setSearch] = useState("");

  if (students.length === 0) {
    return <p className="muted">No active students found. An admin can create student accounts.</p>;
  }

  const selected = new Set(selectedIds);
  const shown = matchingStudents(students, search);

  function toggle(id) {
    onChange(selected.has(id) ? selectedIds.filter((value) => value !== id) : [...selectedIds, id]);
  }

  return (
    <>
      <div className="field">
        <label htmlFor={searchId}>Search students</label>
        <input
          id={searchId}
          type="search"
          placeholder="Name or email"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          onKeyDown={ignoreEnter}
        />
      </div>
      {shown.length === 0 ? (
        <p className="muted">No student matches this search.</p>
      ) : (
        <div className="checkbox-list">
          <label className="checkbox-item">
            <input
              type="checkbox"
              checked={shown.every((student) => selected.has(student.id))}
              onChange={() => onChange(toggleShown(shown, selectedIds))}
            />
            <strong>Select all ({shown.length})</strong>
          </label>
          {shown.map((student) => (
            <label key={student.id} className="checkbox-item">
              <input
                type="checkbox"
                checked={selected.has(student.id)}
                onChange={() => toggle(student.id)}
              />
              <span>
                {student.fullName} <span className="muted small">{student.email}</span>
                {student.deactivated && <span className="muted small"> (deactivated)</span>}
              </span>
            </label>
          ))}
        </div>
      )}
    </>
  );
}
