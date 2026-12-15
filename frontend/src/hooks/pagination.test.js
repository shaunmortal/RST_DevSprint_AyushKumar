import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { clampPage, nextPosition, pageCount } from "./pagination.js";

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

describe("nextPosition", () => {
  const position = { list: "/users", page: 3, total: 41 };

  test("another list starts on page 1, without the total of the old one", () => {
    assert.deepEqual(nextPosition(position, "/users?role=Student", undefined, 20), {
      list: "/users?role=Student",
      page: 1,
      total: 0,
    });
  });

  test("a page that could not be loaded keeps the total, so the buttons stay", () => {
    assert.deepEqual(nextPosition(position, "/users", undefined, 20), position);
  });

  test("a new total moves back to the last page that still exists", () => {
    assert.deepEqual(nextPosition(position, "/users", 40, 20), {
      list: "/users",
      page: 2,
      total: 40,
    });
  });
});
