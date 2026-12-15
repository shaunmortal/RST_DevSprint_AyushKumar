import { useCallback, useEffect, useMemo, useState } from "react";

import { api, clearToken, getToken, setToken, setUnauthorizedHandler } from "../api/client.js";
import { AuthContext } from "./authContext.js";

/** Keeps the logged-in user in memory; the JWT itself lives in localStorage so a refresh stays logged in. */
export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(() => Boolean(getToken()));

  const logout = useCallback(() => {
    clearToken();
    setUser(null);
  }, []);

  useEffect(() => {
    setUnauthorizedHandler(logout);
    if (!getToken()) {
      return;
    }
    // Re-check the saved token with the server: it may have expired or the account may be deactivated.
    api("/auth/me")
      .then(setUser)
      .catch(() => logout())
      .finally(() => setLoading(false));
  }, [logout]);

  const login = useCallback(async (email, password) => {
    const data = await api("/auth/login", { method: "POST", body: { email, password } });
    setToken(data.token);
    setUser(data.user);
    return data.user;
  }, []);

  const value = useMemo(() => ({ user, loading, login, logout }), [user, loading, login, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
