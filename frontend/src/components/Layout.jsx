import { NavLink, Outlet } from "react-router";

import { useAuth } from "../auth/authContext.js";
import { Badge } from "./ui.jsx";

const NAV_BY_ROLE = {
  Admin: [
    ["/dashboard", "Dashboard"],
    ["/users", "Users"],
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

export function Layout() {
  const { user, logout } = useAuth();

  return (
    <div className="app">
      <header className="topbar">
        <div className="topbar-inner">
          <span className="brand">
            <span className="brand-mark" aria-hidden="true">
              ES
            </span>
            ExamSphere
          </span>
          <nav className="nav" aria-label="Main">
            {NAV_BY_ROLE[user.role].map(([to, label]) => (
              <NavLink key={to} to={to} className="nav-link">
                {label}
              </NavLink>
            ))}
          </nav>
          <div className="user-menu">
            <span className="user-name">{user.fullName}</span>
            <Badge>{user.role}</Badge>
            <button type="button" className="btn btn-ghost btn-sm" onClick={logout}>
              Log out
            </button>
          </div>
        </div>
      </header>
      <main className="container">
        <Outlet />
      </main>
    </div>
  );
}
