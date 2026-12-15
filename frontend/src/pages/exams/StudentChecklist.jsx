/** Checkbox list of students with "Select all". `selectedIds` is an array of user ids. */
export default function StudentChecklist({ students, selectedIds, onChange }) {
  if (students.length === 0) {
    return <p className="muted">No active students found. An admin can create student accounts.</p>;
  }

  const selected = new Set(selectedIds);
  const allSelected = students.every((student) => selected.has(student.id));

  function toggle(id) {
    onChange(selected.has(id) ? selectedIds.filter((value) => value !== id) : [...selectedIds, id]);
  }

  function toggleAll() {
    onChange(allSelected ? [] : students.map((student) => student.id));
  }

  return (
    <div className="checkbox-list">
      <label className="checkbox-item">
        <input type="checkbox" checked={allSelected} onChange={toggleAll} />
        <strong>Select all ({students.length})</strong>
      </label>
      {students.map((student) => (
        <label key={student.id} className="checkbox-item">
          <input
            type="checkbox"
            checked={selected.has(student.id)}
            onChange={() => toggle(student.id)}
          />
          <span>
            {student.fullName} <span className="muted small">{student.email}</span>
          </span>
        </label>
      ))}
    </div>
  );
}
