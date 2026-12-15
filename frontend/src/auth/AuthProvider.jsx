import { useCallback, useEffect, useMemo, useState } from "react";

import { api, clearToken, getToken, setToken, setUnauthorizedHandler } from "../api/client.js";
import { AuthContext } from "./authContext.js";

/** Keeps the logged-in user in memory; the JWT is in sessionStorage (see api/client.js). */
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

  const startSession = useCallback((data) => {
    setToken(data.token);
    setUser(data.user);
    return data.user;
  }, []);

  const login = useCallback(
    async (email, password) =>
      startSession(await api("/auth/login", { method: "POST", body: { email, password } })),
    [startSession],
  );

  /** Ends every session of this account; this tab goes on with the new token. */
  const changePassword = useCallback(
    async (currentPassword, newPassword) =>
      startSession(
        await api("/auth/change-password", {
          method: "POST",
          body: { currentPassword, newPassword },
        }),
      ),
    [startSession],
  );

  const value = useMemo(
    () => ({ user, loading, login, changePassword, logout }),
    [user, loading, login, changePassword, logout],
  );
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
