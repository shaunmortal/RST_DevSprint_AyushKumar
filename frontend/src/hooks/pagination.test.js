import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { clampPage, pageCount } from "./pagination.js";

describe("pageCount", () => {
  test("a last page that is not full counts as a page", () => {
    assert.equal(pageCount(40, 20), 2);
    assert.equal(pageCount(41, 20), 3);
  });

  test("an empty list has one page", () => {
    assert.equal(pageCount(0, 20), 1);
  });
});

describe("clampPage", () => {
  test("a page of the list stays", () => {
    assert.equal(clampPage(2, 3), 2);
    assert.equal(clampPage(3, 3), 3);
  });

  test("after the last row of the last page is deleted, the page before it is shown", () => {
    const pagesAfterDelete = pageCount(40, 20);

    assert.equal(clampPage(3, pagesAfterDelete), 2);
  });

  test("never goes below page 1", () => {
    assert.equal(clampPage(0, 3), 1);
    assert.equal(clampPage(1, pageCount(0, 20)), 1);
  });
});
