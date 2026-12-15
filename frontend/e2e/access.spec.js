import { expect, RAHUL, signIn, submitSignIn, test } from "./support.js";

test("a wrong password shows the error and does not sign in", async ({ page }) => {
  await submitSignIn(page, { ...RAHUL, password: "not-the-password" });

  await expect(page.getByRole("alert")).toHaveText("Invalid email or password.");
  await expect(page).toHaveURL("/login");
});

test("a student who opens an admin address does not get the page", async ({ page }) => {
  await signIn(page, RAHUL);

  await page.goto("/users");

  await expect(page.getByRole("heading", { name: "My exams" })).toBeVisible();
  await expect(page).toHaveURL("/my-exams");
  await expect(page.getByRole("heading", { name: "Users" })).toBeHidden();
});
