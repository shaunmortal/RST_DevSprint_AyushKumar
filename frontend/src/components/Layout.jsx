import { useState } from "react";
import { NavLink, Outlet } from "react-router";

import { useAuth } from "../auth/authContext.js";
import { ChangePasswordModal } from "../auth/ChangePasswordModal.jsx";
import { AppHeader } from "./AppHeader.jsx";

const NAV_BY_ROLE = {
  Admin: [
    ["/dashboard", "Dashboard"],
    ["/users", "Users"],
    ["/student-groups", "Student groups"],
    ["/subjects", "Subjects"],
    ["/questions", "Questions"],
    ["/exams", "Exams"],
    ["/results", "Results"],
    ["/activity", "Activity logs"],
  ],
  Examiner: [
    ["/dashboard", "Dashboard"],
    ["/subjects", "Subjects"],
    ["/questions", "Question bank"],
    ["/exams", "Exams"],
    ["/results", "Results"],
    ["/activity", "Activity logs"],
  ],
  Student: [
    ["/my-exams", "My exams"],
    ["/my-results", "My results"],
  ],
};

/** Header strip, then a sidebar for staff or a top navigation bar for students (they have two pages). */
export function Layout() {
  const { user, logout } = useAuth();
  const [changingPassword, setChangingPassword] = useState(false);
  const links = NAV_BY_ROLE[user.role].map(([to, label]) => (
    <NavLink key={to} to={to} className="nav-link">
      {label}
    </NavLink>
  ));

  return (
    <div className="app">
      <AppHeader>
        <div className="user-menu">
          <span className="user-name">{user.fullName}</span>
          <span className="user-role">{user.role}</span>
          <button type="button" className="btn btn-sm" onClick={() => setChangingPassword(true)}>
            Change password
          </button>
          <button type="button" className="btn btn-sm" onClick={logout}>
            Log out
          </button>
        </div>
      </AppHeader>
      {user.role === "Student" ? (
        <>
          <nav className="topnav" aria-label="Main">
            {links}
          </nav>
          <main className="container">
            <Outlet />
          </main>
        </>
      ) : (
        <div className="app-body">
          <nav className="sidebar" aria-label="Main">
            {links}
          </nav>
          <main className="content">
            <Outlet />
          </main>
        </div>
      )}
      {changingPassword && <ChangePasswordModal onClose={() => setChangingPassword(false)} />}
    </div>
  );
}
