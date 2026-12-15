import { useCallback, useEffect, useState } from "react";

import { api } from "../api/client.js";

/**
 * Loads `path` from the API; loads again when the path changes or reload() is called.
 * Pass null as the path to skip loading.
 *
 * Returns { data, error, loading, refreshing, reload }:
 * - loading: nothing loaded yet for this path (show a spinner)
 * - refreshing: reload() in progress; the previous data is still shown
 */
export function useApi(path) {
  const [version, setVersion] = useState(0);
  const [result, setResult] = useState({ path: null, key: null, data: null, error: null });
  const key = path ? `${path}#${version}` : null;

  useEffect(() => {
    if (!key) {
      return undefined;
    }
    const controller = new AbortController();
    api(path, { signal: controller.signal })
      .then((data) => setResult({ path, key, data, error: null }))
      .catch((error) => {
        if (error.name !== "AbortError") {
          setResult({ path, key, data: null, error });
        }
      });
    return () => controller.abort();
  }, [path, key]);

  const reload = useCallback(() => setVersion((value) => value + 1), []);
  const samePath = Boolean(path) && result.path === path;
  return {
    data: samePath ? result.data : null,
    error: samePath ? result.error : null,
    loading: Boolean(path) && !samePath,
    refreshing: samePath && result.key !== key,
    reload,
  };
}
