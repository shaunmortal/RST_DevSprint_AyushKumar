import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { csvFileError, MAX_CSV_BYTES } from "./csvFile.js";

describe("csvFileError", () => {
  test("asks for a file when none is chosen", () => {
    assert.equal(csvFileError(null), "Choose a CSV file.");
  });

  test("accepts a .csv file of up to 1 MB, whatever the letter case of its extension", () => {
    assert.equal(csvFileError({ name: "users.csv", size: 1 }), undefined);
    assert.equal(csvFileError({ name: "USERS.CSV", size: MAX_CSV_BYTES }), undefined);
  });

  test("refuses another kind of file", () => {
    assert.equal(
      csvFileError({ name: "users.csv.xlsx", size: 1 }),
      "Only .csv files can be imported.",
    );
  });

  test("refuses a file the server would find too large", () => {
    assert.equal(
      csvFileError({ name: "users.csv", size: MAX_CSV_BYTES + 1 }),
      "The file must be at most 1 MB.",
    );
  });
});
