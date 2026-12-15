// Page arithmetic for usePagedApi, kept apart from React so it can be tested.

/** How many pages `total` rows fill. An empty list still has one (empty) page. */
export function pageCount(total, pageSize) {
  return Math.max(1, Math.ceil(total / pageSize));
}

/** The page itself, or the nearest one that exists: a delete can leave the last page without rows. */
export function clampPage(page, pages) {
  return Math.min(Math.max(1, page), pages);
}

/**
 * Where a list stands after a render: `position` is { list, page, total } of the render before, `loadedTotal` is
 * undefined while no page is loaded. Another list, such as after a filter change, starts on page 1. A page that could
 * not be loaded keeps the last total, so Previous and Next stay and the user can try again.
 */
export function nextPosition(position, list, loadedTotal, pageSize) {
  const before = position.list === list ? position : { list, page: 1, total: 0 };
  const total = loadedTotal ?? before.total;
  return { list, page: clampPage(before.page, pageCount(total, pageSize)), total };
}
