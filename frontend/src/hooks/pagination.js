// Page arithmetic for usePagedApi, kept apart from React so it can be tested.

/** How many pages `total` rows fill. An empty list still has one (empty) page. */
export function pageCount(total, pageSize) {
  return Math.max(1, Math.ceil(total / pageSize));
}

/** The page itself, or the nearest one that exists: a delete can leave the last page without rows. */
export function clampPage(page, pages) {
  return Math.min(Math.max(1, page), pages);
}
