import { ANANYA, expect, signIn, test } from "./support.js";

test("a student sees an exam as soon as its examiner publishes it", async ({
  page,
  examinerPage,
}) => {
  const title = "Arithmetic Warm-up";
  const examCard = page.getByRole("article").filter({ hasText: title });
  const refreshList = page.getByRole("button", { name: "Refresh" });
  await signIn(page, ANANYA);

  await examinerPage.getByRole("link", { name: "Exams", exact: true }).click();
  await examinerPage.getByRole("link", { name: "Create exam" }).click();
  await examinerPage.getByLabel("Title").fill(title);
  await examinerPage.getByLabel("Subject").selectOption("Mathematics");
  await examinerPage.getByRole("checkbox", { name: "What is 15% of 200?" }).check();
  await examinerPage.getByRole("checkbox", { name: "What is 12 × 8?" }).check();
  await examinerPage.getByLabel("Passing marks").fill("2");
  await examinerPage.getByRole("checkbox", { name: ANANYA.email }).check();
  await examinerPage.getByRole("button", { name: "Create exam" }).click();

  await expect(examinerPage.getByText("Draft", { exact: true })).toBeVisible();
  await refreshList.click();
  await expect(refreshList).toBeEnabled();
  await expect(examCard).toBeHidden();

  await examinerPage.getByRole("button", { name: "Publish", exact: true }).click();
  await expect(examinerPage.getByText("Published", { exact: true })).toBeVisible();
  await refreshList.click();
  // The form proposes a start in an hour, so the student sees the exam but cannot start it yet.
  await expect(examCard).toContainText("Upcoming");
  await expect(examCard).toContainText("4 (pass mark 2)");
  await expect(examCard.getByRole("link", { name: "Start exam" })).toBeHidden();
});
