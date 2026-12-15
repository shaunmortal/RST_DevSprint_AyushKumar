import assert from "node:assert/strict";
import { describe, test } from "node:test";

import { passwordChangeErrors, passwordError } from "./passwordRules.js";

const VALID = {
  currentPassword: "Current@123",
  newPassword: "Changed@123",
  repeatedPassword: "Changed@123",
};

/** The names of the fields that have an error. */
const invalidFields = (changes) =>
  Object.entries(passwordChangeErrors({ ...VALID, ...changes }))
    .filter(([, error]) => error)
    .map(([field]) => field);

describe("password rules", () => {
  test("accepts 8 to 128 characters, spaces included", () => {
    assert.equal(passwordError("12345678"), undefined);
    assert.equal(passwordError("        "), undefined);
    assert.equal(passwordError("x".repeat(128)), undefined);
    assert.match(passwordError("1234567"), /8 to 128/);
    assert.match(passwordError("x".repeat(129)), /8 to 128/);
  });

  test("accepts a complete change", () => {
    assert.deepEqual(invalidFields({}), []);
  });

  test("asks for the current password", () => {
    assert.deepEqual(invalidFields({ currentPassword: "" }), ["currentPassword"]);
  });

  test("refuses the same password again", () => {
    const same = { newPassword: VALID.currentPassword, repeatedPassword: VALID.currentPassword };
    assert.deepEqual(invalidFields(same), ["newPassword"]);
  });

  test("refuses a repeated password with a typing mistake", () => {
    assert.deepEqual(invalidFields({ repeatedPassword: "Changed@132" }), ["repeatedPassword"]);
  });

  test("an empty form names the two fields that must be filled first", () => {
    const empty = { currentPassword: "", newPassword: "", repeatedPassword: "" };
    assert.deepEqual(invalidFields(empty), ["currentPassword", "newPassword"]);
  });
});
