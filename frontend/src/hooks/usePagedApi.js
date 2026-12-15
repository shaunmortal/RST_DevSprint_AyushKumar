import { useState } from "react";

import { apiPage, withQuery } from "../api/client.js";
import { clampPage, pageCount } from "./pagination.js";
import { useApi } from "./useApi.js";

const PAGE_SIZE = 10;

/**
 * Loads one page of a long list. `filters` are query parameters; changing one goes back to page 1.
 *
 * Returns { data, total, error, loading, reload, pagination }:
 * - data: the rows of the page (null until loaded); the page before stays until the next one arrives
 * - total: how many rows match the filters
 * - pagination: the props of <Pagination>
 */
export function usePagedApi(path, filters) {
  const list = withQuery(path, filters);
  const [position, setPosition] = useState({ list, page: 1 });
  const result = useApi(withQuery(path, { ...filters, page: position.page, pageSize: PAGE_SIZE }), {
    load: apiPage,
    scope: list,
  });

  const total = result.data?.total ?? 0;
  const pages = pageCount(total, PAGE_SIZE);
  const lastKnownPage = result.data ? clampPage(position.page, pages) : position.page;
  const page = position.list === list ? lastKnownPage : 1;
  // Set while rendering, so React starts over with the right page before it shows or loads the wrong one.
  if (position.list !== list || position.page !== page) {
    setPosition({ list, page });
  }

  // The last row of the last page was deleted: the page before it is on its way.
  const isMovingBack = total > 0 && result.data.items.length === 0;
  return {
    data: isMovingBack ? null : (result.data?.items ?? null),
    total,
    error: result.error,
    loading: result.loading || isMovingBack,
    reload: result.reload,
    pagination: { page, pages, onChange: (next) => setPosition({ list, page: next }) },
  };
}
