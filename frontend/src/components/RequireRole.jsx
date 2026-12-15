import { Navigate, useLocation } from "react-router";

import { homePathFor, useAuth } from "../auth/authContext.js";
import { Loading } from "./ui.jsx";

/**
 * Route guard for the UI only. The API enforces the same roles on every endpoint,
 * so hiding a page here is a convenience, not the security boundary.
 */
export function RequireRole({ roles, children }) {
  const { user, loading } = useAuth();
  const location = useLocation();

  if (loading) {
    return <Loading label="Checking your session..." />;
  }
  if (!user) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  }
  if (roles && !roles.includes(user.role)) {
    return <Navigate to={homePathFor(user.role)} replace />;
  }
  return children;
}
