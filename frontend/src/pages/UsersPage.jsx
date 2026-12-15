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
import { usePagedApi } from "../hooks/usePagedApi.js";
import { formatDateTime } from "../utils/format.js";
import { CsvImportModal } from "./admin/CsvImportModal.jsx";
import { UserFormModal } from "./admin/UserFormModal.jsx";
import { useAction } from "./admin/helpers.js";

const ROLE_FILTERS = [
  ["", "All roles"],
  ["Admin", "Admins"],
  ["Examiner", "Examiners"],
  ["Student", "Students"],
];

function UserRow({ user, isSelf, busy, onEdit, onToggleActive }) {
  return (
    <tr>
      <td>
        {user.fullName} {isSelf && <span className="muted small">(you)</span>}
      </td>
      <td>{user.email}</td>
      <td>
        <Badge>{user.role}</Badge>
      </td>
      <td>
        {user.isActive ? (
          <Badge tone="success">Active</Badge>
        ) : (
          <Badge tone="danger">Inactive</Badge>
        )}
      </td>
      <td>{formatDateTime(user.createdAtUtc)}</td>
      <td>
        <button type="button" className="btn btn-sm" onClick={onEdit}>
          Edit
        </button>{" "}
        <button
          type="button"
          className="btn btn-sm"
          onClick={onToggleActive}
          disabled={busy || isSelf}
          title={isSelf ? "You cannot deactivate your own account." : undefined}
        >
          {user.isActive ? "Deactivate" : "Activate"}
        </button>
      </td>
    </tr>
  );
}

export default function UsersPage() {
  const { user: currentUser } = useAuth();
  const [role, setRole] = useState("");
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");
  const [importing, setImporting] = useState(false);
  const [notice, setNotice] = useState(null);
  // null = closed, { user: null } = new user, { user } = edit that user
  const [dialog, setDialog] = useState(null);
  const {
    data: users,
    error,
    loading,
    reload,
    pagination,
  } = usePagedApi("/users", { role, search });
  const status = useAction();

  function handleSearch(event) {
    event.preventDefault();
    setSearch(searchInput.trim());
  }

  function toggleActive(target) {
    status.run(async () => {
      await api(`/users/${target.id}/status`, {
        method: "PATCH",
        body: { isActive: !target.isActive },
      });
      reload();
    });
  }

  function handleSaved() {
    // A new user can be on another page of the list, so say that the save worked.
    setNotice(dialog.user ? "User saved." : "User created.");
    setDialog(null);
    reload();
  }

  function handleImported(message) {
    setNotice(message);
    setImporting(false);
    reload();
  }

  return (
    <>
      <PageHeader
        title="Users"
        subtitle="Create accounts, change roles and activate or deactivate users."
      >
        <button type="button" className="btn" onClick={() => setImporting(true)}>
          Import CSV
        </button>
        <button type="button" className="btn btn-primary" onClick={() => setDialog({ user: null })}>
          New user
        </button>
      </PageHeader>

      <div aria-live="polite">{notice && <p className="alert alert-success">{notice}</p>}</div>

      <form className="toolbar" onSubmit={handleSearch}>
        <div className="field">
          <label htmlFor="users-role">Role</label>
          <select id="users-role" value={role} onChange={(event) => setRole(event.target.value)}>
            {ROLE_FILTERS.map(([value, label]) => (
              <option key={label} value={value}>
                {label}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="users-search">Search</label>
          <input
            id="users-search"
            type="search"
            placeholder="Name or email"
            value={searchInput}
            onChange={(event) => setSearchInput(event.target.value)}
          />
        </div>
        <button type="submit" className="btn">
          Search
        </button>
      </form>

      <ErrorAlert error={error || status.error} />
      {loading && <Loading />}
      {users && users.length === 0 && (
        <EmptyState title="No users found">Try a different role or search.</EmptyState>
      )}
      {users && users.length > 0 && (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th scope="col">Name</th>
                <th scope="col">Email</th>
                <th scope="col">Role</th>
                <th scope="col">Status</th>
                <th scope="col">Created</th>
                <th scope="col">Actions</th>
              </tr>
            </thead>
            <tbody>
              {users.map((user) => (
                <UserRow
                  key={user.id}
                  user={user}
                  isSelf={user.id === currentUser.id}
                  busy={status.busy}
                  onEdit={() => setDialog({ user })}
                  onToggleActive={() => toggleActive(user)}
                />
              ))}
            </tbody>
          </table>
        </div>
      )}
      <Pagination {...pagination} label="Pages of the user list" />

      {dialog && (
        <UserFormModal user={dialog.user} onClose={() => setDialog(null)} onSaved={handleSaved} />
      )}
      {importing && (
        <CsvImportModal
          path="/users/import"
          item="user"
          maxRows={200}
          onClose={() => setImporting(false)}
          onImported={handleImported}
        >
          One user per row, below the column headings of the template. The role is Admin, Examiner
          or Student; an empty role means Student. Every password needs 8 to 128 characters.
        </CsvImportModal>
      )}
    </>
  );
}
