import { useCallback, useEffect, useState } from "react";

import { api } from "../api/client.js";

/**
 * Loads `path` from the API; loads again when the path changes or reload() is called.
 * Pass null as the path to skip loading. `load` replaces the plain JSON request.
 *
 * Returns { data, error, loading, refreshing, reload }:
 * - loading: nothing loaded yet for this path (show a spinner)
 * - refreshing: reload() in progress; the previous data is still shown
 *
 * Paths with the same `scope`, such as the pages of one list, count as one: going from one to the other is a
 * refresh, so the page does not jump and the clicked button keeps the focus.
 */
export function useApi(path, { load = api, scope = path } = {}) {
  const [version, setVersion] = useState(0);
  const [result, setResult] = useState({ scope: null, key: null, data: null, error: null });
  const key = path ? `${path}#${version}` : null;

  useEffect(() => {
    if (!key) {
      return undefined;
    }
    const controller = new AbortController();
    load(path, { signal: controller.signal })
      .then((data) => setResult({ scope, key, data, error: null }))
      .catch((error) => {
        if (error.name !== "AbortError") {
          setResult({ scope, key, data: null, error });
        }
      });
    return () => controller.abort();
  }, [path, key, load, scope]);

  const reload = useCallback(() => setVersion((value) => value + 1), []);
  const sameScope = Boolean(path) && result.scope === scope;
  return {
    data: sameScope ? result.data : null,
    error: sameScope ? result.error : null,
    loading: Boolean(path) && !sameScope,
    refreshing: sameScope && result.key !== key,
    reload,
  };
}
