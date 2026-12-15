import { useId, useState } from "react";

import { ErrorAlert, Loading } from "../../components/ui.jsx";
import { useApi } from "../../hooks/useApi.js";
import { addGroupMembers } from "./studentSelection.js";

/**
 * Ticks all students of a group in one step. The exam saves the students, not the group, so it does not
 * change when the group does.
 */
export default function AddStudentGroup({ selectedIds, onChange }) {
  const selectId = useId();
  const [groupId, setGroupId] = useState("");
  const { data: groups, error, loading } = useApi("/student-groups");

  if (loading) {
    return <Loading />;
  }
  if (error) {
    return <ErrorAlert error={error} />;
  }
  if (groups.length === 0) {
    return <p className="hint">No student groups yet. An admin can create them.</p>;
  }

  function addGroup() {
    const group = groups.find((item) => String(item.id) === groupId);
    onChange(addGroupMembers(selectedIds, group));
    setGroupId("");
  }

  return (
    <div className="toolbar">
      <div className="field">
        <label htmlFor={selectId}>Add a student group</label>
        <select id={selectId} value={groupId} onChange={(event) => setGroupId(event.target.value)}>
          <option value="">Choose a group</option>
          {groups.map((group) => (
            <option key={group.id} value={group.id}>
              {group.name} ({group.studentIds.length})
            </option>
          ))}
        </select>
      </div>
      <button type="button" className="btn" disabled={!groupId} onClick={addGroup}>
        Add group
      </button>
    </div>
  );
}
