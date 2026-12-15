import { createContext, useContext } from "react";

export const AuthContext = createContext(null);

/** { user, loading, login(email, password), logout() } */
export function useAuth() {
  return useContext(AuthContext);
}

/** Where each role lands after login. */
export function homePathFor(role) {
  return role === "Student" ? "/my-exams" : "/dashboard";
}
