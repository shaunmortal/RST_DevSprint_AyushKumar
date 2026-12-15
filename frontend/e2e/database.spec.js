import { expect, test } from "@playwright/test";

import { isDisposableDatabase } from "./database.js";

test("only a database whose name ends with _e2e may be dropped", () => {
  expect(isDisposableDatabase("Host=localhost;Database=invigilo_e2e;Username=postgres")).toBe(true);
  expect(isDisposableDatabase("host=localhost; database = invigilo_e2e ")).toBe(true);

  expect(isDisposableDatabase("")).toBe(false);
  expect(isDisposableDatabase("Host=localhost;Username=postgres_e2e")).toBe(false);
  expect(isDisposableDatabase("Host=localhost;Database=invigilo")).toBe(false);
  expect(isDisposableDatabase("Host=localhost;Database=invigilo_e2e_copy")).toBe(false);
  expect(isDisposableDatabase("Host=localhost;Database=invigilo_e2e;Database=invigilo")).toBe(
    false,
  );
  expect(isDisposableDatabase("Host=localhost;Database=invigilo_e2e;DB=invigilo")).toBe(false);
});
